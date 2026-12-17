using System;
using System.Collections.Generic;
using DeadTide.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeadTide.Unity
{
    public sealed class WorldBuilder : MonoBehaviour
    {
        public const string RoadShaderName = "DeadTide/WetRoad";
        public const string SkyShaderName = "DeadTide/AtmosphericSky";

        private readonly Dictionary<MapThemeId, GameObject> _mapRoots = new Dictionary<MapThemeId, GameObject>();
        private readonly Dictionary<string, Material> _roadMaterials = new Dictionary<string, Material>();

        private GameObject _skyDome;
        private Material _skyMaterial;
        private MeshRenderer _roadRenderer;
        private Light _sunLight;
        private Light _flashlight;
        private ParticleSystem _rainParticles;
        private ParticleSystem _moteParticles;

        private MapThemeId _activeTheme = (MapThemeId)(-1);
        private float _lightningTimer;
        private float _lightningWait = 6f;

        public void Initialize(Light sunLight)
        {
            _sunLight = sunLight;
            BuildSkyDome();
            BuildSharedRoad();
            BuildSquadFlashlight();
            BuildAtmosphereParticles();
        }

        public void ApplyLevelEnvironment(CombatSimulation sim)
        {
            if (sim == null) return;
            MapThemeDef map = sim.CurrentMap;
            MoodDef mood = sim.CurrentMood;

            if (_activeTheme != map.Id)
            {
                _activeTheme = map.Id;
                foreach (var kv in _mapRoots) kv.Value.SetActive(kv.Key == map.Id);
                if (!_mapRoots.TryGetValue(map.Id, out GameObject root))
                {
                    root = BuildMapGeometry(map.Id);
                    _mapRoots[map.Id] = root;
                }
                root.SetActive(true);

                if (_roadRenderer != null)
                {
                    _roadRenderer.sharedMaterial = GetOrCreateRoadMaterial(map.RoadTexture);
                }
            }

            // Apply lighting & mood (High-Contrast Daylight Bridge + Golden Hour + Dark Storm/Night)
            float dark = mood.Darkness;
            float fogFrac = mood.FogFactor;

            Color skyTop = Color.Lerp(DeadTideApp.ToColor(map.SkyTop), new Color(0.03f, 0.04f, 0.07f), dark * 0.85f);
            Color skyMid = Color.Lerp(DeadTideApp.ToColor(map.SkyMid), new Color(0.06f, 0.08f, 0.13f), dark * 0.82f);
            Color skyHor = Color.Lerp(DeadTideApp.ToColor(map.SkyHorizon), new Color(0.11f, 0.13f, 0.19f), dark * 0.78f);

            if (_skyMaterial != null)
            {
                _skyMaterial.SetColor("_SkyTop", skyTop);
                _skyMaterial.SetColor("_SkyMid", skyMid);
                _skyMaterial.SetColor("_SkyHorizon", skyHor);
                _skyMaterial.SetVector("_SunDir", DeadTideApp.ToUnity(map.SunDirection));
                _skyMaterial.SetColor("_SunColor", DeadTideApp.ToColor(map.SunColor) * (1.25f * (1f - dark * 0.65f)));
            }

            if (_sunLight != null)
            {
                _sunLight.color = DeadTideApp.ToColor(map.SunColor);
                _sunLight.intensity = map.SunIntensity * (1f - dark * 0.72f);
                _sunLight.transform.rotation = Quaternion.LookRotation(-DeadTideApp.ToUnity(map.SunDirection));
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = DeadTideApp.ToColor(map.AmbientSky) * (1f - dark * 0.55f);
            RenderSettings.ambientEquatorColor = skyHor * 0.55f;
            RenderSettings.ambientGroundColor = DeadTideApp.ToColor(map.AmbientGround) * (1f - dark * 0.45f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Color.Lerp(DeadTideApp.ToColor(map.FogColor), new Color(0.05f, 0.06f, 0.09f), dark * 0.75f);
            RenderSettings.fogStartDistance = map.FogNear * (1f - 0.72f * fogFrac);
            RenderSettings.fogEndDistance = Mathf.Max(55f, map.FogFar * (1f - 0.58f * fogFrac));

            if (_roadRenderer != null && _roadRenderer.sharedMaterial != null)
            {
                float wet = Mathf.Clamp01(map.Wetness + mood.WetBoost);
                _roadRenderer.sharedMaterial.SetFloat("_Wetness", wet);
                _roadRenderer.sharedMaterial.SetFloat("_RainAmount", map.StormChance > 0.01f ? 1f : 0f);
            }

            if (_flashlight != null)
            {
                _flashlight.enabled = dark > 0.35f;
                _flashlight.intensity = Mathf.Lerp(0f, 18f, Mathf.Clamp01((dark - 0.35f) * 2f));
            }

            if (_rainParticles != null)
            {
                var em = _rainParticles.emission;
                em.enabled = map.StormChance > 0.01f && sim.Save.GraphicsTier >= GraphicsTier.Medium;
            }
        }

        public void UpdateEnvironment(CombatSimulation sim, float dt)
        {
            if (sim == null) return;

            if (_skyDome != null)
            {
                _skyDome.transform.position = new Vector3(sim.SquadX, 0f, sim.SquadZ);
            }
            if (_flashlight != null && _flashlight.enabled)
            {
                _flashlight.transform.position = new Vector3(sim.SquadX, 2.2f, sim.SquadZ + sim.SquadRadius);
                _flashlight.transform.rotation = Quaternion.Euler(10f, sim.AimYaw * Mathf.Rad2Deg, 0f);
            }
            if (_rainParticles != null)
            {
                _rainParticles.transform.position = new Vector3(sim.SquadX, 16f, sim.SquadZ + 22f);
            }
            if (_moteParticles != null)
            {
                _moteParticles.transform.position = new Vector3(sim.SquadX, 3f, sim.SquadZ + 18f);
            }

            if (sim.CurrentMap.StormChance > 0.01f && _skyMaterial != null)
            {
                _lightningWait -= dt;
                if (_lightningWait <= 0f)
                {
                    _lightningTimer = 0.25f;
                    _lightningWait = UnityEngine.Random.Range(4.5f, 11f);
                }
                _lightningTimer = Mathf.Max(0f, _lightningTimer - dt);
                _skyMaterial.SetFloat("_Lightning", _lightningTimer > 0f ? 2.2f : 0f);
            }
        }

        private void BuildSkyDome()
        {
            _skyDome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _skyDome.name = "AtmosphericSkyDome";
            _skyDome.transform.SetParent(transform, false);
            _skyDome.transform.localScale = Vector3.one * 2400f;
            Destroy(_skyDome.GetComponent<Collider>());

            Shader skyShader = Shader.Find(SkyShaderName) ?? Shader.Find("Universal Render Pipeline/Unlit");
            _skyMaterial = new Material(skyShader);
            MeshRenderer mr = _skyDome.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _skyMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private void BuildSharedRoad()
        {
            var roadGo = GameObject.CreatePrimitive(PrimitiveType.Plane);
            roadGo.name = "MainRoad";
            roadGo.transform.SetParent(transform, false);
            roadGo.transform.position = new Vector3(0f, 0f, 360f);
            roadGo.transform.localScale = new Vector3(GameCatalog.RoadWidth / 10f, 1f, 95f);
            _roadRenderer = roadGo.GetComponent<MeshRenderer>();
            _roadRenderer.sharedMaterial = GetOrCreateRoadMaterial("road-asphalt");
            _roadRenderer.receiveShadows = true;
        }

        private Material GetOrCreateRoadMaterial(string roadKey)
        {
            if (_roadMaterials.TryGetValue(roadKey, out Material mat)) return mat;
            Shader roadShader = Shader.Find(RoadShaderName) ?? Shader.Find("Universal Render Pipeline/Lit");
            mat = new Material(roadShader);
            Texture2D c = Resources.Load<Texture2D>($"Textures/Ground/{roadKey}-c");
            Texture2D n = Resources.Load<Texture2D>($"Textures/Ground/{roadKey}-n");
            Texture2D orm = Resources.Load<Texture2D>($"Textures/Ground/{roadKey}-orm");
            if (c != null) mat.SetTexture("_BaseMap", c);
            if (n != null) mat.SetTexture("_BumpMap", n);
            if (orm != null) mat.SetTexture("_OrmMap", orm);
            mat.SetVector("_Tiling", new Vector4(0.111f, 0.055f, 0f, 0f));
            _roadMaterials[roadKey] = mat;
            return mat;
        }

        private GameObject BuildMapGeometry(MapThemeId id)
        {
            var root = new GameObject($"Map_{id}");
            root.transform.SetParent(transform, false);

            switch (id)
            {
                case MapThemeId.Bridge:
                    BuildBridgeWorld(root.transform);
                    break;
                case MapThemeId.Downtown:
                    BuildDowntownWorld(root.transform);
                    break;
                case MapThemeId.Forest:
                    BuildForestWorld(root.transform);
                    break;
                case MapThemeId.Desert:
                    BuildDesertWorld(root.transform);
                    break;
                case MapThemeId.DeadWoods:
                    BuildDeadWoodsWorld(root.transform);
                    break;
                case MapThemeId.FactoryDistrict:
                    BuildFactoryWorld(root.transform);
                    break;
            }
            return root;
        }

        private void BuildBridgeWorld(Transform parent)
        {
            // Concrete barriers, steel guardrails, glowing skyscraper skyline & soaring bridge towers inspired by pasted.png
            Material concreteMat = MakeLitMat(new Color(0.55f, 0.56f, 0.58f), 0.35f);
            Material steelMat = MakeLitMat(new Color(0.24f, 0.28f, 0.36f), 0.55f, 0.65f);
            Material glassTowerMat = MakeLitMat(new Color(0.45f, 0.62f, 0.85f), 0.78f, 0.35f);
            Material waterMat = MakeLitMat(new Color(0.08f, 0.25f, 0.45f), 0.92f, 0.1f);

            SpawnBox(parent, "BridgeDeckUnder", new Vector3(0f, -0.45f, 360f), new Vector3(11.4f, 0.9f, 950f), concreteMat);
            SpawnBox(parent, "WaterPlane", new Vector3(0f, -28f, 360f), new Vector3(1600f, 0.5f, 1600f), waterMat, false);

            for (int side = -1; side <= 1; side += 2)
            {
                SpawnBox(parent, $"Curb_{side}", new Vector3(side * 4.85f, 0.65f, 360f), new Vector3(0.55f, 1.3f, 950f), concreteMat);
                SpawnBox(parent, $"RailTop_{side}", new Vector3(side * 5.0f, 1.45f, 360f), new Vector3(0.18f, 0.18f, 950f), steelMat);
            }

            // Suspension bridge towers every 135m
            for (float z = 80f; z <= 640f; z += 135f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    SpawnBox(parent, $"Tower_{z}_{side}", new Vector3(side * 5.6f, 11f, z), new Vector3(1.4f, 28f, 2.2f), steelMat);
                }
                SpawnBox(parent, $"Crossbeam_{z}", new Vector3(0f, 21f, z), new Vector3(12.6f, 1.5f, 2.0f), steelMat);
            }

            // Distant sunlit metropolitan skyline flanking the elevated highway
            var rng = new System.Random(101);
            for (float z = -40f; z < 800f; z += 34f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float dist = 42f + (float)rng.NextDouble() * 95f;
                    float w = 16f + (float)rng.NextDouble() * 24f;
                    float h = 45f + (float)rng.NextDouble() * 140f;
                    SpawnBox(parent, $"Skyscraper_{z}_{side}", new Vector3(side * dist, h * 0.5f - 28f, z), new Vector3(w, h, w), glassTowerMat);
                }
            }
        }

        private void BuildDowntownWorld(Transform parent)
        {
            Material sidewalk = MakeLitMat(new Color(0.36f, 0.36f, 0.39f), 0.35f);
            Material brick = MakeLitMat(new Color(0.52f, 0.30f, 0.25f), 0.28f);
            Material lampGlow = MakeEmissiveMat(new Color(1.0f, 0.72f, 0.38f), 2.5f);

            for (int side = -1; side <= 1; side += 2)
            {
                SpawnBox(parent, $"Sidewalk_{side}", new Vector3(side * 7.2f, 0.1f, 360f), new Vector3(5.2f, 0.25f, 950f), sidewalk);
            }

            var rng = new System.Random(202);
            for (float z = 10f; z < 700f; z += 26f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float h = 14f + (float)rng.NextDouble() * 28f;
                    float w = 11f + (float)rng.NextDouble() * 8f;
                    SpawnBox(parent, $"Building_{z}_{side}", new Vector3(side * 16.5f, h * 0.5f, z), new Vector3(w, h, 18f), brick);
                    SpawnBox(parent, $"Lamp_{z}_{side}", new Vector3(side * 5.1f, 3.2f, z), new Vector3(0.18f, 6.4f, 0.18f), sidewalk);
                    SpawnBox(parent, $"LampHead_{z}_{side}", new Vector3(side * 4.5f, 6.3f, z), new Vector3(0.6f, 0.2f, 0.35f), lampGlow, false);
                }
            }
        }

        private void BuildForestWorld(Transform parent)
        {
            Material grass = GetOrCreateRoadMaterial("grass");
            Material trunk = MakeLitMat(new Color(0.32f, 0.22f, 0.14f), 0.18f);
            Material foliage = MakeLitMat(new Color(0.16f, 0.36f, 0.18f), 0.22f);

            SpawnBox(parent, "ForestGround", new Vector3(0f, -0.08f, 360f), new Vector3(600f, 0.1f, 950f), grass, false);
            var rng = new System.Random(303);
            for (float z = 0f; z < 680f; z += 9f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * (7.5f + (float)rng.NextDouble() * 24f);
                    float h = 6f + (float)rng.NextDouble() * 7f;
                    SpawnBox(parent, $"Trunk_{z}_{side}", new Vector3(x, h * 0.3f, z), new Vector3(0.65f, h * 0.6f, 0.65f), trunk);
                    SpawnBox(parent, $"Canopy_{z}_{side}", new Vector3(x, h * 0.72f, z), new Vector3(3.4f, h * 0.55f, 3.4f), foliage);
                }
            }
        }

        private void BuildDesertWorld(Transform parent)
        {
            Material sand = GetOrCreateRoadMaterial("sand");
            Material mesa = MakeLitMat(new Color(0.72f, 0.39f, 0.23f), 0.15f);
            Material rail = MakeLitMat(new Color(0.66f, 0.68f, 0.71f), 0.48f, 0.55f);

            SpawnBox(parent, "DesertPlain", new Vector3(0f, -0.08f, 360f), new Vector3(1200f, 0.1f, 950f), sand, false);
            for (int side = -1; side <= 1; side += 2)
            {
                SpawnBox(parent, $"GuardRail_{side}", new Vector3(side * 5.05f, 0.62f, 360f), new Vector3(0.1f, 0.32f, 950f), rail);
            }
            var rng = new System.Random(404);
            for (float z = 20f; z < 750f; z += 55f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float h = 24f + (float)rng.NextDouble() * 48f;
                    float w = 18f + (float)rng.NextDouble() * 26f;
                    SpawnBox(parent, $"Mesa_{z}_{side}", new Vector3(side * (75f + (float)rng.NextDouble() * 70f), h * 0.5f, z), new Vector3(w, h, w), mesa);
                }
            }
        }

        private void BuildDeadWoodsWorld(Transform parent)
        {
            Material deadGrass = GetOrCreateRoadMaterial("deadgrass");
            Material deadWood = MakeLitMat(new Color(0.24f, 0.22f, 0.20f), 0.15f);
            Material stone = MakeLitMat(new Color(0.45f, 0.44f, 0.48f), 0.22f);

            SpawnBox(parent, "DeadGround", new Vector3(0f, -0.08f, 360f), new Vector3(600f, 0.1f, 950f), deadGrass, false);
            var rng = new System.Random(505);
            for (float z = 8f; z < 650f; z += 11f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * (6.8f + (float)rng.NextDouble() * 14f);
                    SpawnBox(parent, $"DeadTree_{z}_{side}", new Vector3(x, 3.2f, z), new Vector3(0.55f, 6.4f, 0.55f), deadWood);
                    if (rng.NextDouble() < 0.6)
                    {
                        SpawnBox(parent, $"Tomb_{z}_{side}", new Vector3(side * 6.0f, 0.55f, z + 3f), new Vector3(0.7f, 1.1f, 0.25f), stone);
                    }
                }
            }
        }

        private void BuildFactoryWorld(Transform parent)
        {
            Material concrete = GetOrCreateRoadMaterial("concrete");
            Material hallMat = MakeLitMat(new Color(0.25f, 0.26f, 0.29f), 0.35f, 0.25f);
            Material containerOrange = MakeLitMat(new Color(0.78f, 0.34f, 0.14f), 0.4f, 0.3f);
            Material containerBlue = MakeLitMat(new Color(0.18f, 0.38f, 0.65f), 0.4f, 0.3f);
            Material sodiumGlow = MakeEmissiveMat(new Color(1.0f, 0.62f, 0.24f), 2.8f);

            SpawnBox(parent, "YardFloor", new Vector3(0f, -0.08f, 360f), new Vector3(450f, 0.1f, 950f), concrete, false);
            for (float z = 25f; z < 640f; z += 42f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    SpawnBox(parent, $"Hall_{z}_{side}", new Vector3(side * 16f, 6.5f, z), new Vector3(12f, 13f, 24f), hallMat);
                    SpawnBox(parent, $"Container_{z}_{side}", new Vector3(side * 7.2f, 1.4f, z + 14f), new Vector3(2.8f, 2.8f, 6.2f), side > 0 ? containerOrange : containerBlue);
                    SpawnBox(parent, $"SodiumLamp_{z}_{side}", new Vector3(side * 5.2f, 7.2f, z), new Vector3(0.7f, 0.25f, 0.4f), sodiumGlow, false);
                }
            }
        }

        private static GameObject SpawnBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool castShadows = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            Destroy(go.GetComponent<Collider>());
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        private static Material MakeLitMat(Color c, float smoothness, float metallic = 0f)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(s);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            return m;
        }

        private static Material MakeEmissiveMat(Color c, float intensity)
        {
            Material m = MakeLitMat(c, 0.6f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * intensity);
            return m;
        }

        private void BuildSquadFlashlight()
        {
            var go = new GameObject("SquadFlashlight");
            go.transform.SetParent(transform, false);
            _flashlight = go.AddComponent<Light>();
            _flashlight.type = LightType.Spot;
            _flashlight.range = 42f;
            _flashlight.spotAngle = 54f;
            _flashlight.color = new Color(0.88f, 0.92f, 1f);
            _flashlight.enabled = false;
        }

        private void BuildAtmosphereParticles()
        {
            var rainGo = new GameObject("StormRain");
            rainGo.transform.SetParent(transform, false);
            _rainParticles = rainGo.AddComponent<ParticleSystem>();
            var rm = _rainParticles.main;
            rm.maxParticles = 900;
            rm.startLifetime = 0.7f;
            rm.startSpeed = 28f;
            rm.startSize = 0.06f;
            rm.startColor = new Color(0.75f, 0.85f, 1f, 0.45f);
            rm.gravityModifier = 0f;
            var rShape = _rainParticles.shape;
            rShape.shapeType = ParticleSystemShapeType.Box;
            rShape.scale = new Vector3(28f, 2f, 44f);
            var rVel = _rainParticles.velocityOverLifetime;
            rVel.enabled = true;
            rVel.y = -26f;
            var rem = _rainParticles.emission;
            rem.rateOverTime = 650f;
            rem.enabled = false;

            var moteGo = new GameObject("AmbientMotes");
            moteGo.transform.SetParent(transform, false);
            _moteParticles = moteGo.AddComponent<ParticleSystem>();
            var mm = _moteParticles.main;
            mm.maxParticles = 240;
            mm.startLifetime = 4f;
            mm.startSpeed = 0.4f;
            mm.startSize = 0.14f;
            mm.startColor = new Color(1f, 0.78f, 0.35f, 0.55f);
            var mShape = _moteParticles.shape;
            mShape.shapeType = ParticleSystemShapeType.Box;
            mShape.scale = new Vector3(22f, 5f, 36f);
            var mem = _moteParticles.emission;
            mem.rateOverTime = 45f;
        }
    }
}
