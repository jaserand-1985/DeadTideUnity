using System.Collections.Generic;
using DeadTide.Core;
using UnityEngine;

namespace DeadTide.Unity
{
    public sealed class CombatVfxAndPhysics : MonoBehaviour
    {
        public const string FireSmokeShaderName = "DeadTide/VfxFireSmoke";
        public const string DecalShaderName = "DeadTide/DecalSplatter";

        private sealed class PhysicsChunk
        {
            public GameObject Go;
            public Rigidbody Rb;
            public MeshRenderer Mr;
            public float Life;
        }

        private sealed class DecalEntry
        {
            public GameObject Go;
            public Material Mat;
            public float Age;
            public float MaxAge;
            public float TargetScale;
            public bool IsBlood;
        }

        private sealed class PuffEntry
        {
            public GameObject Go;
            public Material Mat;
            public Vector3 Vel;
            public float Age;
            public float Life;
            public float StartScale;
            public float EndScale;
        }

        private readonly List<PhysicsChunk> _chunks = new List<PhysicsChunk>(96);
        private readonly List<DecalEntry> _decals = new List<DecalEntry>(180);
        private readonly List<PuffEntry> _puffs = new List<PuffEntry>(120);
        private readonly List<GameObject> _tracers = new List<GameObject>(128);
        private readonly List<float> _tracerAges = new List<float>(128);
        private readonly List<GameObject> _rockets = new List<GameObject>(32);

        private Shader _fireSmokeShader;
        private Shader _decalShader;
        private Shader _unlitShader;
        private Shader _litShader;
        private Light _boomLight;
        private float _boomLightTimer;
        private CrowdRenderer _crowds;

        public void Initialize(CrowdRenderer crowds)
        {
            _crowds = crowds;
            _fireSmokeShader = Shader.Find(FireSmokeShaderName) ?? Shader.Find("Universal Render Pipeline/Unlit");
            _decalShader = Shader.Find(DecalShaderName) ?? Shader.Find("Universal Render Pipeline/Unlit");
            _unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            _litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            var lightGo = new GameObject("ExplosionFlashLight");
            lightGo.transform.SetParent(transform, false);
            _boomLight = lightGo.AddComponent<Light>();
            _boomLight.type = LightType.Point;
            _boomLight.color = new Color(1f, 0.62f, 0.25f);
            _boomLight.range = 32f;
            _boomLight.intensity = 0f;
        }

        public void ClearAll()
        {
            foreach (var c in _chunks) if (c.Go != null) Destroy(c.Go);
            foreach (var d in _decals) if (d.Go != null) Destroy(d.Go);
            foreach (var p in _puffs) if (p.Go != null) Destroy(p.Go);
            foreach (var t in _tracers) if (t != null) Destroy(t);
            foreach (var r in _rockets) if (r != null) Destroy(r);
            _chunks.Clear();
            _decals.Clear();
            _puffs.Clear();
            _tracers.Clear();
            _tracerAges.Clear();
            _rockets.Clear();
        }

        public void ProcessEventsAndUpdate(CombatSimulation sim, CameraDirector cam, DeadTideAudio audio, float dt)
        {
            if (sim == null) return;
            bool gore = sim.Save.GoreEnabled;

            for (int i = 0; i < sim.Events.Count; i++)
            {
                SimEvent ev = sim.Events[i];
                Vector3 pos = DeadTideApp.ToUnity(ev.Position);
                Vector3 endOrDir = DeadTideApp.ToUnity(ev.EndOrDir);
                Color col = DeadTideApp.ToColor(ev.Color);

                switch (ev.Type)
                {
                    case SimEventType.ShotTracer:
                        SpawnTracer(pos, endOrDir, col, ev.Magnitude);
                        break;
                    case SimEventType.FlameJet:
                        SpawnPuff(pos, new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(0.4f, 1.3f), 16f), 0.35f, 1.25f, 0.36f, col, true);
                        break;
                    case SimEventType.Explosion:
                        SpawnExplosion(pos, ev.Magnitude);
                        break;
                    case SimEventType.ShockwaveRing:
                        SpawnPuff(new Vector3(pos.x, 0.12f, pos.z), Vector3.zero, 0.5f, ev.Magnitude * 1.4f, 0.35f, col, true);
                        break;
                    case SimEventType.ScorchDecal:
                        SpawnDecal(pos, ev.Magnitude, new Color(0.06f, 0.06f, 0.07f, 0.85f), false);
                        break;
                    case SimEventType.BloodDecal:
                        if (gore) SpawnDecal(pos, ev.Magnitude, col, true);
                        break;
                    case SimEventType.BloodSpray:
                        if (gore) SpawnParticleChunks(pos, Vector3.up, col, 10, 4.5f, 0.12f, false);
                        break;
                    case SimEventType.SeveredGib:
                        if (gore) SpawnGibChunk(pos, endOrDir, ev.Magnitude, ev.Part, col);
                        break;
                    case SimEventType.RagdollBlast:
                        if (gore) SpawnParticleChunks(pos, endOrDir, col, 14, 6.5f, 0.2f, false);
                        break;
                    case SimEventType.ArcadeSparkBurst:
                    case SimEventType.EnergyDissolve:
                        SpawnParticleChunks(pos, Vector3.up, col, 8, 5.2f, 0.14f, true);
                        break;
                    case SimEventType.NonGoreKnockback:
                        SpawnParticleChunks(pos, endOrDir, col, 6, 4.8f, 0.18f, true);
                        break;
                    case SimEventType.CrateShatter:
                        SpawnParticleChunks(pos, Vector3.up, col, 10, 5.5f, 0.24f, false);
                        break;
                    case SimEventType.CameraImpulse:
                        cam?.AddShake(ev.Magnitude);
                        break;
                    case SimEventType.AudioCue:
                        audio?.PlayCue(ev.Text, pos);
                        break;
                }
            }

            SyncRocketVisuals(sim);
            UpdateRuntimeEffects(dt);
        }

        private void SpawnTracer(Vector3 start, Vector3 end, Color col, float scale)
        {
            if (_tracers.Count > 120) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Tracer";
            go.transform.SetParent(transform, false);
            Destroy(go.GetComponent<Collider>());
            Vector3 mid = (start + end) * 0.5f;
            Vector3 dir = end - start;
            float len = Mathf.Max(0.45f, dir.magnitude);
            go.transform.position = mid;
            if (dir.sqrMagnitude > 1e-4f) go.transform.rotation = Quaternion.LookRotation(dir.normalized);
            go.transform.localScale = new Vector3(0.06f * scale, 0.06f * scale, len);

            var mat = new Material(_unlitShader);
            mat.SetColor("_BaseColor", col * 2.2f);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            _tracers.Add(go);
            _tracerAges.Add(0.065f);
        }

        private void SpawnExplosion(Vector3 pos, float magnitude)
        {
            for (int i = 0; i < 4; i++)
            {
                Vector3 vel = new Vector3(Random.Range(-1.8f, 1.8f), Random.Range(1.5f, 4.2f), Random.Range(-1.8f, 1.8f));
                SpawnPuff(pos, vel, 0.5f * magnitude, 2.6f * magnitude, 0.52f, Color.white, true);
                SpawnPuff(pos + Vector3.up * 0.3f, vel * 0.65f, 0.7f * magnitude, 3.8f * magnitude, 1.25f, new Color(0.45f, 0.45f, 0.48f, 0.75f), false);
            }
            if (_boomLight != null)
            {
                _boomLight.transform.position = pos + Vector3.up * 1.4f;
                _boomLight.intensity = 28f * magnitude;
                _boomLightTimer = 0.22f;
            }
        }

        private void SpawnPuff(Vector3 pos, Vector3 vel, float startScale, float endScale, float life, Color col, bool isFire)
        {
            if (_puffs.Count >= 110)
            {
                if (_puffs[0].Go != null) Destroy(_puffs[0].Go);
                _puffs.RemoveAt(0);
            }
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = isFire ? "FirePuff" : "SmokePuff";
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * startScale;
            Destroy(go.GetComponent<Collider>());
            var mat = new Material(_fireSmokeShader);
            mat.SetFloat("_IsFire", isFire ? 1f : 0f);
            mat.SetFloat("_Age", 0f);
            mat.SetColor("_SmokeColor", col);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;

            _puffs.Add(new PuffEntry
            {
                Go = go,
                Mat = mat,
                Vel = vel,
                Age = 0f,
                Life = life,
                StartScale = startScale,
                EndScale = endScale
            });
        }

        private void SpawnDecal(Vector3 pos, float radius, Color col, bool isBlood)
        {
            if (_decals.Count >= 170)
            {
                if (_decals[0].Go != null) Destroy(_decals[0].Go);
                _decals.RemoveAt(0);
            }
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = isBlood ? "BloodDecal" : "ScorchDecal";
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(pos.x, 0.025f + _decals.Count * 0.0001f, pos.z);
            go.transform.rotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
            go.transform.localScale = Vector3.one * (isBlood ? radius * 0.6f : radius * 2.1f);
            Destroy(go.GetComponent<Collider>());

            var mat = new Material(_decalShader);
            mat.SetColor("_Color", col);
            mat.SetFloat("_IsBlood", isBlood ? 1f : 0f);
            mat.SetFloat("_Spread", isBlood ? 0.35f : 1.0f);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;

            _decals.Add(new DecalEntry
            {
                Go = go,
                Mat = mat,
                Age = 0f,
                MaxAge = isBlood ? 18f : 22f,
                TargetScale = radius * 2.2f,
                IsBlood = isBlood
            });
        }

        private void SpawnGibChunk(Vector3 pos, Vector3 impulseDir, float scale, BodyPartMask part, Color tint)
        {
            var gibMeshes = _crowds?.GetGibMeshes("wwzombie");
            Mesh chosen = null;
            if (gibMeshes != null && gibMeshes.Count > 0)
            {
                int idx = part == BodyPartMask.Head ? 1 : part == BodyPartMask.LeftArm ? 2 : part == BodyPartMask.RightArm ? 3 : 0;
                chosen = gibMeshes[Mathf.Clamp(idx, 0, gibMeshes.Count - 1)];
            }
            SpawnPhysicsChunk(pos, impulseDir * Random.Range(4f, 8.5f) + Vector3.up * Random.Range(3f, 6.5f),
                tint, 0.32f * scale, chosen, false);
        }

        private void SpawnParticleChunks(Vector3 pos, Vector3 dir, Color col, int count, float speed, float size, bool emissive)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 vel = dir.normalized * speed * Random.Range(0.4f, 1.2f) +
                              new Vector3(Random.Range(-1f, 1f), Random.Range(0.3f, 1.3f), Random.Range(-1f, 1f)) * speed * 0.6f;
                SpawnPhysicsChunk(pos, vel, col, size, null, emissive);
            }
        }

        private void SpawnPhysicsChunk(Vector3 pos, Vector3 velocity, Color col, float scale, Mesh customMesh, bool emissive)
        {
            if (_chunks.Count >= 88)
            {
                if (_chunks[0].Go != null) Destroy(_chunks[0].Go);
                _chunks.RemoveAt(0);
            }
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "PhysChunk";
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * scale;
            if (customMesh != null)
            {
                go.GetComponent<MeshFilter>().sharedMesh = customMesh;
                go.transform.localScale = Vector3.one * (scale * 3.5f);
            }

            var mat = new Material(emissive ? _unlitShader : _litShader);
            mat.SetColor("_BaseColor", emissive ? col * 1.8f : col);
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;

            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.mass = 1f;
            rb.linearVelocity = velocity;
            rb.angularVelocity = Random.insideUnitSphere * 12f;

            _chunks.Add(new PhysicsChunk { Go = go, Rb = rb, Mr = mr, Life = 2.6f });
        }

        private void SyncRocketVisuals(CombatSimulation sim)
        {
            int rocketCount = 0;
            for (int i = 0; i < sim.Projectiles.Count; i++)
            {
                ProjectileState pr = sim.Projectiles[i];
                if (!pr.IsRocket || pr.Dead) continue;
                while (_rockets.Count <= rocketCount)
                {
                    var rGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    rGo.name = "RocketProjectile";
                    rGo.transform.SetParent(transform, false);
                    rGo.transform.localScale = new Vector3(0.14f, 0.35f, 0.14f);
                    Destroy(rGo.GetComponent<Collider>());
                    var rMat = new Material(_litShader);
                    rMat.SetColor("_BaseColor", new Color(0.95f, 0.35f, 0.12f));
                    rMat.EnableKeyword("_EMISSION");
                    rMat.SetColor("_EmissionColor", new Color(1.8f, 0.6f, 0.15f));
                    rGo.GetComponent<MeshRenderer>().sharedMaterial = rMat;
                    _rockets.Add(rGo);
                }
                GameObject vis = _rockets[rocketCount++];
                vis.SetActive(true);
                vis.transform.position = new Vector3(pr.X, pr.Y, pr.Z);
                vis.transform.rotation = Quaternion.LookRotation(new Vector3(pr.Vx, 0f, pr.Vz).normalized) * Quaternion.Euler(90f, 0f, 0f);
            }
            for (int i = rocketCount; i < _rockets.Count; i++) _rockets[i].SetActive(false);
        }

        private void UpdateRuntimeEffects(float dt)
        {
            if (_boomLightTimer > 0f && _boomLight != null)
            {
                _boomLightTimer = Mathf.Max(0f, _boomLightTimer - dt);
                if (_boomLightTimer <= 0f) _boomLight.intensity = 0f;
                else _boomLight.intensity = Mathf.Lerp(0f, _boomLight.intensity, dt * 8f);
            }

            for (int i = _tracers.Count - 1; i >= 0; i--)
            {
                _tracerAges[i] -= dt;
                if (_tracerAges[i] <= 0f)
                {
                    if (_tracers[i] != null) Destroy(_tracers[i]);
                    _tracers.RemoveAt(i);
                    _tracerAges.RemoveAt(i);
                }
            }

            Camera cam = Camera.main;
            for (int i = _puffs.Count - 1; i >= 0; i--)
            {
                PuffEntry p = _puffs[i];
                p.Age += dt;
                float u = Mathf.Clamp01(p.Age / p.Life);
                if (u >= 1f)
                {
                    if (p.Go != null) Destroy(p.Go);
                    _puffs.RemoveAt(i);
                    continue;
                }
                p.Go.transform.position += p.Vel * dt;
                p.Go.transform.localScale = Vector3.one * Mathf.Lerp(p.StartScale, p.EndScale, u);
                if (cam != null) p.Go.transform.rotation = cam.transform.rotation;
                p.Mat.SetFloat("_Age", u);
            }

            for (int i = _decals.Count - 1; i >= 0; i--)
            {
                DecalEntry d = _decals[i];
                d.Age += dt;
                if (d.Age > d.MaxAge)
                {
                    if (d.Go != null) Destroy(d.Go);
                    _decals.RemoveAt(i);
                    continue;
                }
                if (d.IsBlood)
                {
                    float spread = Mathf.Lerp(0.4f, 1.15f, Mathf.Clamp01(d.Age * 0.7f));
                    d.Mat.SetFloat("_Spread", spread);
                    d.Go.transform.localScale = Vector3.one * Mathf.Lerp(d.TargetScale * 0.35f, d.TargetScale, Mathf.Clamp01(d.Age * 0.9f));
                }
            }

            for (int i = _chunks.Count - 1; i >= 0; i--)
            {
                PhysicsChunk c = _chunks[i];
                c.Life -= dt;
                if (c.Go != null && c.Go.transform.position.y < 0.08f && c.Rb != null && c.Rb.linearVelocity.y < 0f)
                {
                    Vector3 v = c.Rb.linearVelocity;
                    v.y = -v.y * 0.32f;
                    v.x *= 0.65f;
                    v.z *= 0.65f;
                    c.Rb.linearVelocity = v;
                }
                if (c.Life <= 0f)
                {
                    if (c.Go != null) Destroy(c.Go);
                    _chunks.RemoveAt(i);
                }
            }
        }
    }
}
