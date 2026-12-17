using System.Collections.Generic;
using DeadTide.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeadTide.Unity
{
    public sealed class CombatVfxAndPhysics : MonoBehaviour
    {
        public const string FireSmokeShaderName = "DeadTide/VfxFireSmoke";
        public const string DecalShaderName = "DeadTide/DecalSplatter";

        private struct TracerInstance
        {
            public Matrix4x4 Matrix;
            public int ColorBucket; // 0=gold, 1=orange, 2=crimson
            public float Life;
        }

        private struct MuzzleInstance
        {
            public Matrix4x4 Matrix;
            public float Life;
        }

        private sealed class PhysicsChunk
        {
            public GameObject Go;
            public Rigidbody Rb;
            public MeshFilter Mf;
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
            public Vector3 MoveVel;
            public float Age;
            public float Life;
            public float StartScale;
            public float EndScale;
        }

        private sealed class ShockwaveEntry
        {
            public GameObject Go;
            public Material Mat;
            public float Age;
            public float Life;
            public float MaxRadius;
            public Color BaseColor;
        }

        private readonly List<TracerInstance> _tracers = new List<TracerInstance>(512);
        private readonly List<Matrix4x4>[] _tracerBuckets =
        {
            new List<Matrix4x4>(256),
            new List<Matrix4x4>(256),
            new List<Matrix4x4>(256)
        };
        private readonly List<MuzzleInstance> _muzzles = new List<MuzzleInstance>(128);
        private readonly List<Matrix4x4> _muzzleMatrices = new List<Matrix4x4>(128);

        private readonly List<PhysicsChunk> _chunks = new List<PhysicsChunk>(96);
        private readonly List<DecalEntry> _decals = new List<DecalEntry>(180);
        private readonly List<PuffEntry> _puffs = new List<PuffEntry>(140);
        private readonly List<ShockwaveEntry> _shockwaves = new List<ShockwaveEntry>(24);
        private readonly List<GameObject> _rockets = new List<GameObject>(48);
        private readonly Dictionary<uint, Material> _cachedLitMaterials = new Dictionary<uint, Material>(64);
        private readonly Dictionary<uint, Material> _cachedUnlitMaterials = new Dictionary<uint, Material>(64);

        private Shader _fireSmokeShader;
        private Shader _decalShader;
        private Shader _unlitShader;
        private Shader _litShader;

        private Mesh _tracerMesh;
        private Material[] _tracerMats;
        private Mesh _muzzleMesh;
        private Material _muzzleMat;
        private Mesh _ringMesh;
        private Material _rocketMat;

        private Light _boomLight;
        private float _boomLightTimer;
        private Light _muzzleLight;
        private float _muzzleLightTimer;
        private CrowdRenderer _crowds;

        public void Initialize(CrowdRenderer crowds)
        {
            _crowds = crowds;
            _fireSmokeShader = Shader.Find(FireSmokeShaderName) ?? Shader.Find("Universal Render Pipeline/Unlit");
            _decalShader = Shader.Find(DecalShaderName) ?? Shader.Find("Universal Render Pipeline/Unlit");
            _unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            _litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            _tracerMesh = BuildUnitCubeMesh();
            _tracerMats = new[]
            {
                MakeHdrInstancedMat(new Color(1.0f, 0.84f, 0.42f) * 2.5f), // Gold
                MakeHdrInstancedMat(new Color(1.0f, 0.56f, 0.16f) * 2.8f), // Rapid orange
                MakeHdrInstancedMat(new Color(1.0f, 0.28f, 0.24f) * 3.0f)  // Hollow-point crimson
            };

            _muzzleMesh = BuildMuzzleStarMesh();
            _muzzleMat = MakeHdrInstancedMat(new Color(1.0f, 0.86f, 0.45f) * 3.2f);
            _ringMesh = BuildRingMesh(32, 0.68f, 1.0f);

            _rocketMat = new Material(_litShader);
            _rocketMat.SetColor("_BaseColor", new Color(0.95f, 0.35f, 0.12f));
            _rocketMat.EnableKeyword("_EMISSION");
            _rocketMat.SetColor("_EmissionColor", new Color(2.2f, 0.72f, 0.18f));

            var lightGo = new GameObject("ExplosionFlashLight");
            lightGo.transform.SetParent(transform, false);
            _boomLight = lightGo.AddComponent<Light>();
            _boomLight.type = LightType.Point;
            _boomLight.color = new Color(1f, 0.58f, 0.22f);
            _boomLight.range = 38f;
            _boomLight.intensity = 0f;

            var mLightGo = new GameObject("SquadMuzzleLight");
            mLightGo.transform.SetParent(transform, false);
            _muzzleLight = mLightGo.AddComponent<Light>();
            _muzzleLight.type = LightType.Point;
            _muzzleLight.color = new Color(1f, 0.82f, 0.42f);
            _muzzleLight.range = 16f;
            _muzzleLight.intensity = 0f;
        }

        public void ClearAll()
        {
            _tracers.Clear();
            _muzzles.Clear();
            foreach (var c in _chunks) if (c.Go != null) Destroy(c.Go);
            foreach (var d in _decals)
            {
                if (d.Go != null) Destroy(d.Go);
                if (d.Mat != null) Destroy(d.Mat);
            }
            foreach (var p in _puffs)
            {
                if (p.Go != null) Destroy(p.Go);
                if (p.Mat != null) Destroy(p.Mat);
            }
            foreach (var s in _shockwaves)
            {
                if (s.Go != null) Destroy(s.Go);
                if (s.Mat != null) Destroy(s.Mat);
            }
            foreach (var r in _rockets) if (r != null) Destroy(r);
            _chunks.Clear();
            _decals.Clear();
            _puffs.Clear();
            _shockwaves.Clear();
            _rockets.Clear();
        }

        private void OnDestroy()
        {
            ClearAll();
            if (_tracerMats != null)
            {
                for (int i = 0; i < _tracerMats.Length; i++) if (_tracerMats[i] != null) Destroy(_tracerMats[i]);
            }
            if (_muzzleMat != null) Destroy(_muzzleMat);
            if (_rocketMat != null) Destroy(_rocketMat);
            foreach (var mat in _cachedLitMaterials.Values) if (mat != null) Destroy(mat);
            foreach (var mat in _cachedUnlitMaterials.Values) if (mat != null) Destroy(mat);
            _cachedLitMaterials.Clear();
            _cachedUnlitMaterials.Clear();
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
                    case SimEventType.MuzzleFlash:
                        SpawnMuzzleFlash(pos, endOrDir, ev.Magnitude);
                        break;
                    case SimEventType.FlameJet:
                        SpawnPuff(pos, new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(0.4f, 1.3f), 16f), 0.35f, 1.25f, 0.36f, col, true);
                        break;
                    case SimEventType.Explosion:
                        SpawnExplosion(pos, ev.Magnitude);
                        break;
                    case SimEventType.BarrelExplode:
                        SpawnBarrelExplosion(pos, ev.Magnitude);
                        break;
                    case SimEventType.ShockwaveRing:
                        SpawnShockwaveRing(pos, ev.Magnitude, col);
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
                    case SimEventType.GatePass:
                        SpawnParticleChunks(pos, new Vector3(0f, 1.8f, 1.5f), col, 12, 6.0f, 0.18f, true);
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
            RenderInstancedBatches();
        }

        private void SpawnTracer(Vector3 start, Vector3 end, Color col, float scale)
        {
            if (_tracers.Count >= 512) return;
            Vector3 mid = (start + end) * 0.5f;
            Vector3 dir = end - start;
            float len = Mathf.Max(0.55f, dir.magnitude);
            Quaternion rot = dir.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(dir.normalized) : Quaternion.identity;
            Matrix4x4 mat = Matrix4x4.TRS(mid, rot, new Vector3(0.065f * scale, 0.065f * scale, len));

            int bucket = (col.r > 0.9f && col.g < 0.4f) ? 2 : (col.g < 0.72f ? 1 : 0);
            _tracers.Add(new TracerInstance { Matrix = mat, ColorBucket = bucket, Life = 0.055f });
        }

        private void SpawnMuzzleFlash(Vector3 pos, Vector3 dir, float scale)
        {
            if (_muzzles.Count < 120)
            {
                Quaternion rot = dir.sqrMagnitude > 1e-4f
                    ? Quaternion.LookRotation(dir.normalized) * Quaternion.Euler(0f, 0f, Random.Range(0f, 180f))
                    : Quaternion.identity;
                Matrix4x4 mat = Matrix4x4.TRS(pos, rot, Vector3.one * (0.38f * scale));
                _muzzles.Add(new MuzzleInstance { Matrix = mat, Life = 0.045f });
            }
            if (_muzzleLight != null)
            {
                _muzzleLight.transform.position = pos + Vector3.up * 0.4f;
                _muzzleLight.intensity = 9.5f;
                _muzzleLightTimer = 0.055f;
            }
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
                _boomLight.intensity = Mathf.Max(_boomLight.intensity, 28f * magnitude);
                _boomLightTimer = 0.22f;
            }
        }

        private void SpawnBarrelExplosion(Vector3 pos, float magnitude)
        {
            for (int i = 0; i < 7; i++)
            {
                Vector3 vel = new Vector3(Random.Range(-3.2f, 3.2f), Random.Range(2.4f, 6.2f), Random.Range(-3.2f, 3.2f));
                SpawnPuff(pos, vel, 0.7f * magnitude, 3.2f * magnitude, 0.58f, Color.white, true);
                SpawnPuff(pos + Vector3.up * 0.4f, vel * 0.72f, 0.9f * magnitude, 4.8f * magnitude, 1.45f, new Color(0.28f, 0.26f, 0.28f, 0.85f), false);
            }
            SpawnParticleChunks(pos + Vector3.up * 0.5f, Vector3.up, new Color(1f, 0.55f, 0.14f), 14, 9.5f, 0.18f, true);
            if (_boomLight != null)
            {
                _boomLight.transform.position = pos + Vector3.up * 1.8f;
                _boomLight.intensity = 44f;
                _boomLightTimer = 0.28f;
            }
        }

        private void SpawnShockwaveRing(Vector3 pos, float maxRadius, Color col)
        {
            if (_shockwaves.Count >= 22)
            {
                if (_shockwaves[0].Mat != null) Destroy(_shockwaves[0].Mat);
                if (_shockwaves[0].Go != null) Destroy(_shockwaves[0].Go);
                _shockwaves.RemoveAt(0);
            }
            var go = new GameObject("ShockwaveRing");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(pos.x, 0.06f, pos.z);
            go.transform.localScale = Vector3.one * 0.4f;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = _ringMesh;
            var mat = new Material(_unlitShader);
            mat.SetFloat("_Surface", 1f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.One);
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = 3000;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetColor("_BaseColor", col * 2.2f);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            _shockwaves.Add(new ShockwaveEntry
            {
                Go = go,
                Mat = mat,
                Age = 0f,
                Life = 0.42f,
                MaxRadius = Mathf.Max(1.5f, maxRadius),
                BaseColor = col * 2.2f
            });
        }

        private void SpawnPuff(Vector3 pos, Vector3 vel, float startScale, float endScale, float life, Color col, bool isFire)
        {
            if (_puffs.Count >= 130)
            {
                if (_puffs[0].Mat != null) Destroy(_puffs[0].Mat);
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
                MoveVel = vel,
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
                if (_decals[0].Mat != null) Destroy(_decals[0].Mat);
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
            Vector3 dNorm = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.up;
            for (int i = 0; i < count; i++)
            {
                Vector3 vel = dNorm * speed * Random.Range(0.4f, 1.2f) +
                              new Vector3(Random.Range(-1f, 1f), Random.Range(0.3f, 1.3f), Random.Range(-1f, 1f)) * speed * 0.6f;
                SpawnPhysicsChunk(pos, vel, col, size, null, emissive);
            }
        }

        private void SpawnPhysicsChunk(Vector3 pos, Vector3 initVel, Color col, float scale, Mesh customMesh, bool emissive)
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
            MeshFilter mf = go.GetComponent<MeshFilter>();
            if (customMesh != null)
            {
                mf.sharedMesh = customMesh;
                go.transform.localScale = Vector3.one * (scale * 3.5f);
            }

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = GetCachedColorMaterial(col, emissive);

            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.mass = 1f;
            rb.linearVelocity = initVel;
            rb.angularVelocity = Random.insideUnitSphere * 12f;

            _chunks.Add(new PhysicsChunk { Go = go, Rb = rb, Mf = mf, Mr = mr, Life = 2.6f });
        }

        private Material GetCachedColorMaterial(Color col, bool emissive)
        {
            Color32 c32 = col;
            uint key = (uint)((c32.r >> 4) | ((c32.g >> 4) << 4) | ((c32.b >> 4) << 8) | (emissive ? 4096 : 0));
            Dictionary<uint, Material> pool = emissive ? _cachedUnlitMaterials : _cachedLitMaterials;
            if (!pool.TryGetValue(key, out Material mat))
            {
                mat = new Material(emissive ? _unlitShader : _litShader);
                mat.SetColor("_BaseColor", emissive ? col * 1.9f : col);
                pool[key] = mat;
            }
            return mat;
        }

        private Material MakeHdrInstancedMat(Color hdrColor)
        {
            var m = new Material(_unlitShader) { enableInstancing = true };
            m.SetColor("_BaseColor", hdrColor);
            return m;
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
                    rGo.GetComponent<MeshRenderer>().sharedMaterial = _rocketMat;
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
                _boomLight.intensity = _boomLightTimer <= 0f ? 0f : Mathf.Lerp(0f, _boomLight.intensity, dt * 8f);
            }
            if (_muzzleLightTimer > 0f && _muzzleLight != null)
            {
                _muzzleLightTimer = Mathf.Max(0f, _muzzleLightTimer - dt);
                if (_muzzleLightTimer <= 0f) _muzzleLight.intensity = 0f;
            }

            for (int i = _tracers.Count - 1; i >= 0; i--)
            {
                TracerInstance t = _tracers[i];
                t.Life -= dt;
                if (t.Life <= 0f) _tracers.RemoveAt(i);
                else _tracers[i] = t;
            }

            for (int i = _muzzles.Count - 1; i >= 0; i--)
            {
                MuzzleInstance m = _muzzles[i];
                m.Life -= dt;
                if (m.Life <= 0f) _muzzles.RemoveAt(i);
                else _muzzles[i] = m;
            }

            for (int i = _shockwaves.Count - 1; i >= 0; i--)
            {
                ShockwaveEntry s = _shockwaves[i];
                s.Age += dt;
                float u = Mathf.Clamp01(s.Age / s.Life);
                if (u >= 1f)
                {
                    if (s.Mat != null) Destroy(s.Mat);
                    if (s.Go != null) Destroy(s.Go);
                    _shockwaves.RemoveAt(i);
                    continue;
                }
                float r = Mathf.Lerp(0.45f, s.MaxRadius, Mathf.Sqrt(u));
                s.Go.transform.localScale = new Vector3(r, 1f, r);
                Color c = s.BaseColor;
                c.a = (1f - u) * 0.9f;
                s.Mat.SetColor("_BaseColor", c);
            }

            Camera cam = Camera.main;
            for (int i = _puffs.Count - 1; i >= 0; i--)
            {
                PuffEntry p = _puffs[i];
                p.Age += dt;
                float u = Mathf.Clamp01(p.Age / p.Life);
                if (u >= 1f)
                {
                    if (p.Mat != null) Destroy(p.Mat);
                    if (p.Go != null) Destroy(p.Go);
                    _puffs.RemoveAt(i);
                    continue;
                }
                p.Go.transform.position += p.MoveVel * dt;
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
                    if (d.Mat != null) Destroy(d.Mat);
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

        private void RenderInstancedBatches()
        {
            for (int b = 0; b < 3; b++) _tracerBuckets[b].Clear();
            for (int i = 0; i < _tracers.Count; i++)
            {
                _tracerBuckets[_tracers[i].ColorBucket].Add(_tracers[i].Matrix);
            }
            for (int b = 0; b < 3; b++)
            {
                if (_tracerBuckets[b].Count == 0) continue;
                var rp = new RenderParams(_tracerMats[b])
                {
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = false
                };
                Graphics.RenderMeshInstanced(rp, _tracerMesh, 0, _tracerBuckets[b]);
            }

            if (_muzzles.Count > 0)
            {
                _muzzleMatrices.Clear();
                for (int i = 0; i < _muzzles.Count; i++) _muzzleMatrices.Add(_muzzles[i].Matrix);
                var mrp = new RenderParams(_muzzleMat)
                {
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = false
                };
                Graphics.RenderMeshInstanced(mrp, _muzzleMesh, 0, _muzzleMatrices);
            }
        }

        private static Mesh BuildUnitCubeMesh()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh m = Instantiate(go.GetComponent<MeshFilter>().sharedMesh);
            Destroy(go);
            return m;
        }

        private static Mesh BuildMuzzleStarMesh()
        {
            var m = new Mesh { name = "MuzzleStar" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f),
                new Vector3(0.5f, 0f, 0.5f),   new Vector3(-0.5f, 0f, 0.5f),
                new Vector3(0f, -0.5f, -0.5f), new Vector3(0f, 0.5f, -0.5f),
                new Vector3(0f, 0.5f, 0.5f),   new Vector3(0f, -0.5f, 0.5f),
            };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7 };
            m.RecalculateNormals();
            return m;
        }

        private static Mesh BuildRingMesh(int segs, float innerR, float outerR)
        {
            var m = new Mesh { name = "ShockwaveRingMesh" };
            var verts = new Vector3[(segs + 1) * 2];
            var tris = new int[segs * 6];
            for (int i = 0; i <= segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                verts[i * 2] = new Vector3(c * innerR, 0f, s * innerR);
                verts[i * 2 + 1] = new Vector3(c * outerR, 0f, s * outerR);
                if (i < segs)
                {
                    int b = i * 2;
                    int t = i * 6;
                    tris[t + 0] = b; tris[t + 1] = b + 1; tris[t + 2] = b + 3;
                    tris[t + 3] = b; tris[t + 4] = b + 3; tris[t + 5] = b + 2;
                }
            }
            m.vertices = verts;
            m.triangles = tris;
            m.RecalculateNormals();
            return m;
        }
    }
}
