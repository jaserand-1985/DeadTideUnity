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
        public const string SkyscraperShaderName = "DeadTide/SkyscraperFacade";
        public const string OceanShaderName = "DeadTide/OceanWater";

        private readonly Dictionary<MapThemeId, GameObject> _mapRoots = new Dictionary<MapThemeId, GameObject>();
        private readonly Dictionary<string, Material> _roadMaterials = new Dictionary<string, Material>();

        private DeadTideAssetCatalog _catalog;
        private GameObject _skyDome;
        private Material _skyMaterial;
        private Material _skyscraperMaterial;
        private Material _oceanMaterial;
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
            _catalog = DeadTideAssetCatalog.LoadOrDefault();
            BuildSharedMaterials();
            BuildSkyDome();
            BuildSharedRoad();
            BuildSquadFlashlight();
            BuildAtmosphereParticles();
        }

        private void BuildSharedMaterials()
        {
            Shader skyShader = Shader.Find(SkyscraperShaderName) ?? Shader.Find("Universal Render Pipeline/Lit");
            _skyscraperMaterial = new Material(skyShader);
            _skyscraperMaterial.SetColor("_BaseColor", new Color(0.64f, 0.70f, 0.80f));
            _skyscraperMaterial.SetColor("_GlassColor", new Color(0.20f, 0.38f, 0.60f));

            Shader oceanShader = Shader.Find(OceanShaderName) ?? Shader.Find("Universal Render Pipeline/Lit");
            _oceanMaterial = new Material(oceanShader);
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

            float dark = mood.Darkness;
            float fogFrac = mood.FogFactor;

            Color skyTop = Color.Lerp(DeadTideApp.ToColor(map.SkyTop), new Color(0.03f, 0.04f, 0.07f), dark * 0.85f);
            Color skyMid = Color.Lerp(DeadTideApp.ToColor(map.SkyMid), new Color(0.06f, 0.08f, 0.13f), dark * 0.82f);
            Color skyHor = Color.Lerp(DeadTideApp.ToColor(map.SkyHorizon), new Color(0.11f, 0.13f, 0.19f), dark * 0.78f);
            Vector3 sunDir = DeadTideApp.ToUnity(map.SunDirection);
            Color sunCol = DeadTideApp.ToColor(map.SunColor);

            if (_skyMaterial != null)
            {
                _skyMaterial.SetColor("_SkyTop", skyTop);
                _skyMaterial.SetColor("_SkyMid", skyMid);
                _skyMaterial.SetColor("_SkyHorizon", skyHor);
                _skyMaterial.SetVector("_SunDir", sunDir);
                _skyMaterial.SetColor("_SunColor", sunCol * (1.25f * (1f - dark * 0.65f)));
            }

            if (_skyscraperMaterial != null)
            {
                _skyscraperMaterial.SetFloat("_NightFactor", Mathf.Clamp01(0.14f + dark * 0.92f));
                _skyscraperMaterial.SetColor("_SkyReflectColor", Color.Lerp(skyHor, skyMid, 0.45f));
            }

            if (_oceanMaterial != null)
            {
                _oceanMaterial.SetVector("_SunDir", sunDir);
                _oceanMaterial.SetColor("_SkyColor", Color.Lerp(skyHor, skyMid, 0.35f));
                _oceanMaterial.SetColor("_SunColor", sunCol * (2.6f * (1f - dark * 0.7f)));
            }

            if (_sunLight != null)
            {
                _sunLight.color = sunCol;
                _sunLight.intensity = map.SunIntensity * (1f - dark * 0.72f);
                _sunLight.transform.rotation = Quaternion.LookRotation(-sunDir);
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = DeadTideApp.ToColor(map.AmbientSky) * (1f - dark * 0.55f);
            RenderSettings.ambientEquatorColor = skyHor * 0.58f;
            RenderSettings.ambientGroundColor = DeadTideApp.ToColor(map.AmbientGround) * (1f - dark * 0.45f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Color.Lerp(DeadTideApp.ToColor(map.FogColor), new Color(0.05f, 0.06f, 0.09f), dark * 0.75f);
            RenderSettings.fogStartDistance = map.FogNear * (1f - 0.72f * fogFrac);
            RenderSettings.fogEndDistance = Mathf.Max(65f, map.FogFar * (1f - 0.58f * fogFrac));

            if (_roadRenderer != null && _roadRenderer.sharedMaterial != null)
            {
                Material rm = _roadRenderer.sharedMaterial;
                float wet = Mathf.Clamp01(map.Wetness + mood.WetBoost);
                bool showLines = map.Id == MapThemeId.Bridge || map.Id == MapThemeId.Downtown ||
                                 map.Id == MapThemeId.Desert || map.Id == MapThemeId.FactoryDistrict;
                rm.SetFloat("_Wetness", wet);
                rm.SetFloat("_RainAmount", map.StormChance > 0.01f ? 1f : 0f);
                rm.SetFloat("_ShowLaneLines", showLines ? 1f : 0f);
                rm.SetFloat("_RoadHalfWidth", GameCatalog.RoadHalfWidth);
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
            roadGo.transform.localScale = new Vector3(GameCatalog.RoadWidth / 10f, 1f, 105f);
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
            mat.SetFloat("_RoadHalfWidth", GameCatalog.RoadHalfWidth);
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

        // =====================================================================
        // 1. HIGHWAY BRIDGE (Sunlit Spectacle, Suspension Towers, Catenary Cables,
        //    BridgeTruss Guardrails, Wrecked Cars, Lit Skyscrapers & OceanWater)
        // =====================================================================
        private void BuildBridgeWorld(Transform parent)
        {
            Material concreteMat = MakeLitMat(new Color(0.56f, 0.58f, 0.62f), 0.35f);
            Material steelMat = MakeLitMat(new Color(0.24f, 0.30f, 0.38f), 0.62f, 0.68f);

            // Vast sparkling animated ocean plane far below the bridge deck
            var oceanGo = GameObject.CreatePrimitive(PrimitiveType.Plane);
            oceanGo.name = "OceanWaterPlane";
            oceanGo.transform.SetParent(parent, false);
            oceanGo.transform.position = new Vector3(0f, -28f, 360f);
            oceanGo.transform.localScale = new Vector3(180f, 1f, 180f);
            Destroy(oceanGo.GetComponent<Collider>());
            MeshRenderer omr = oceanGo.GetComponent<MeshRenderer>();
            omr.sharedMaterial = _oceanMaterial;
            omr.shadowCastingMode = ShadowCastingMode.Off;

            // Concrete bridge box-girder deck under the asphalt road
            float hw = GameCatalog.RoadHalfWidth;
            SpawnBox(parent, "BridgeDeckConcrete", new Vector3(0f, -0.75f, 360f), new Vector3(GameCatalog.RoadWidth + 2.6f, 1.45f, 1020f), concreteMat);

            for (int side = -1; side <= 1; side += 2)
            {
                // Sidewalk shoulder shelf & edge coping
                SpawnBox(parent, $"BridgeShoulder_{side}", new Vector3(side * (hw + 0.55f), 0.14f, 360f), new Vector3(1.1f, 0.32f, 1020f), concreteMat);
            }

            // Steel truss guardrails every 18m + Jersey Barriers + Streetlights + occasional Wrecked Cars
            for (float z = -18f; z <= 738f; z += 18f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    if (_catalog != null && _catalog.BridgeTrussSegment != null)
                    {
                        PlacePrefab(parent, _catalog.BridgeTrussSegment, new Vector3(side * (hw + 0.85f), 0.25f, z),
                            side > 0 ? 180f : 0f, 1.0f, uniformScale: true);
                    }
                    else
                    {
                        SpawnBox(parent, $"Curb_{z}_{side}", new Vector3(side * (hw + 0.35f), 0.65f, z), new Vector3(0.45f, 1.3f, 18f), concreteMat);
                    }

                    if (_catalog != null && _catalog.JerseyBarrier != null && ((int)z % 36 == 0))
                    {
                        PlacePrefab(parent, _catalog.JerseyBarrier, new Vector3(side * (hw - 0.15f), 0f, z + 6f), 0f, 1.0f, uniformScale: true);
                    }
                }
            }

            // Streetlights & roadside WreckedCars along the bridge lanes
            var carRng = new System.Random(115);
            for (float z = 28f; z < 690f; z += 36f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    if (_catalog != null && _catalog.Streetlight != null)
                    {
                        PlacePrefab(parent, _catalog.Streetlight, new Vector3(side * (hw + 0.72f), 0.25f, z),
                            side > 0 ? -90f : 90f, 6.2f, uniformScale: false);
                    }
                    if (_catalog != null && _catalog.WreckedCar != null && carRng.NextDouble() < 0.28)
                    {
                        float yaw = side * 6f + (float)(carRng.NextDouble() * 16.0 - 8.0);
                        PlacePrefab(parent, _catalog.WreckedCar, new Vector3(side * (hw - 0.15f), 0f, z + 14f),
                            yaw, 1.45f, uniformScale: false);
                    }
                }
            }

            // Soaring Suspension Bridge Towers + Catenary Main Cables + Vertical Suspenders every 120m
            var towerZs = new List<float>();
            for (float z = 60f; z <= 660f; z += 120f)
            {
                towerZs.Add(z);
                if (_catalog != null && _catalog.BridgeTower != null)
                {
                    PlacePrefab(parent, _catalog.BridgeTower, new Vector3(0f, 0f, z), 0f, 1.0f, uniformScale: true, snapBottomToGround: false);
                }
                else
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        SpawnBox(parent, $"FallbackTower_{z}_{side}", new Vector3(side * (hw + 0.65f), 19f, z), new Vector3(1.5f, 38f, 2.2f), steelMat);
                    }
                }
            }

            for (int ti = 0; ti < towerZs.Count - 1; ti++)
            {
                BuildSuspensionCableSpan(parent, towerZs[ti], towerZs[ti + 1], hw + 0.65f, 38.2f, 8.5f, steelMat);
            }

            // Distant Sunlit Metropolitan Skyscraper Skyline using DeadTide/SkyscraperFacade shader!
            BuildUrbanSkyline(parent, seed: 101, startDist: 44f, maxDist: 145f, baseY: -28f, stepZ: 28f, minH: 52f, maxH: 158f);
        }

        private void BuildSuspensionCableSpan(Transform parent, float zA, float zB, float xAbs, float topY, float midY, Material cableMat)
        {
            const int segs = 16;
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * xAbs;
                Vector3 prev = new Vector3(x, topY, zA);
                for (int i = 1; i <= segs; i++)
                {
                    float u = i / (float)segs;
                    float z = Mathf.Lerp(zA, zB, u);
                    float sag = 4f * u * (1f - u);
                    float y = Mathf.Lerp(topY, midY, sag);
                    Vector3 cur = new Vector3(x, y, z);

                    // Main thick suspension cable segment
                    Vector3 mid = (prev + cur) * 0.5f;
                    Vector3 dir = cur - prev;
                    var cable = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    cable.name = $"MainCable_{zA}_{side}_{i}";
                    cable.transform.SetParent(parent, false);
                    cable.transform.position = mid;
                    cable.transform.rotation = Quaternion.FromToRotation(Vector3.up, dir.normalized);
                    cable.transform.localScale = new Vector3(0.32f, dir.magnitude * 0.52f, 0.32f);
                    Destroy(cable.GetComponent<Collider>());
                    MeshRenderer mr = cable.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = cableMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;

                    // Vertical suspender hanger wire down to the deck every 2 steps
                    if (i < segs && i % 2 == 0)
                    {
                        float h = Mathf.Max(0.5f, cur.y - 1.4f);
                        var hanger = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        hanger.name = $"Suspender_{zA}_{side}_{i}";
                        hanger.transform.SetParent(parent, false);
                        hanger.transform.position = new Vector3(x, 1.4f + h * 0.5f, cur.z);
                        hanger.transform.localScale = new Vector3(0.08f, h * 0.5f, 0.08f);
                        Destroy(hanger.GetComponent<Collider>());
                        MeshRenderer hmr = hanger.GetComponent<MeshRenderer>();
                        hmr.sharedMaterial = cableMat;
                        hmr.shadowCastingMode = ShadowCastingMode.Off;
                    }

                    prev = cur;
                }
            }
        }

        private void BuildUrbanSkyline(Transform parent, int seed, float startDist, float maxDist, float baseY, float stepZ, float minH, float maxH)
        {
            var rng = new System.Random(seed);
            for (float z = -50f; z < 820f; z += stepZ)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float dist = startDist + (float)rng.NextDouble() * (maxDist - startDist);
                    float w = 16f + (float)rng.NextDouble() * 22f;
                    float d = 16f + (float)rng.NextDouble() * 20f;
                    float h = minH + (float)rng.NextDouble() * (maxH - minH);
                    SpawnBox(parent, $"Skyscraper_{z}_{side}", new Vector3(side * dist, baseY + h * 0.5f, z), new Vector3(w, h, d), _skyscraperMaterial);

                    // Architectural stepped crown on taller skyscrapers
                    if (h > (minH + maxH) * 0.55f)
                    {
                        float crownH = 12f + (float)rng.NextDouble() * 22f;
                        SpawnBox(parent, $"Crown_{z}_{side}", new Vector3(side * dist, baseY + h + crownH * 0.5f, z), new Vector3(w * 0.62f, crownH, d * 0.62f), _skyscraperMaterial);
                    }
                }
            }
        }

        // =====================================================================
        // 2. DOWNTOWN (Real City Buildings, Traffic Lights, Bollards, Wrecked Cars)
        // =====================================================================
        private void BuildDowntownWorld(Transform parent)
        {
            Material sidewalk = MakeLitMat(new Color(0.36f, 0.36f, 0.40f), 0.35f);
            float hw = GameCatalog.RoadHalfWidth;

            for (int side = -1; side <= 1; side += 2)
            {
                SpawnBox(parent, $"Sidewalk_{side}", new Vector3(side * (hw + 2.8f), 0.1f, 360f), new Vector3(5.6f, 0.24f, 1020f), sidewalk);
            }

            var rng = new System.Random(202);
            for (float z = 8f; z < 720f; z += 22f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    if (_catalog != null)
                    {
                        GameObject bldg = (rng.NextDouble() < 0.55 ? _catalog.BuildingMedium : _catalog.BuildingSmall);
                        if (bldg != null)
                        {
                            PlacePrefab(parent, bldg, new Vector3(side * (hw + 11.5f), 0.2f, z),
                                side > 0 ? -90f : 90f, 15f + (float)rng.NextDouble() * 9f, uniformScale: false);
                        }
                        if (_catalog.Streetlight != null)
                        {
                            PlacePrefab(parent, _catalog.Streetlight, new Vector3(side * (hw + 0.7f), 0.2f, z),
                                side > 0 ? -90f : 90f, 6.4f, uniformScale: false);
                        }
                        if (_catalog.TrafficLight != null && ((int)z % 44 == 0))
                        {
                            PlacePrefab(parent, _catalog.TrafficLight, new Vector3(side * (hw + 0.9f), 0.2f, z + 8f),
                                side > 0 ? -90f : 90f, 5.6f, uniformScale: false);
                        }
                        if (_catalog.Bollard != null)
                        {
                            PlacePrefab(parent, _catalog.Bollard, new Vector3(side * (hw + 0.35f), 0.2f, z + 5f), 0f, 1.05f, uniformScale: false);
                            PlacePrefab(parent, _catalog.Bollard, new Vector3(side * (hw + 0.35f), 0.2f, z + 11f), 0f, 1.05f, uniformScale: false);
                        }
                        if (_catalog.Planter != null && rng.NextDouble() < 0.5)
                        {
                            PlacePrefab(parent, _catalog.Planter, new Vector3(side * (hw + 2.4f), 0.2f, z + 14f), 0f, 1.3f, uniformScale: false);
                        }
                        if (_catalog.StopSign != null && ((int)z % 66 == 0))
                        {
                            PlacePrefab(parent, _catalog.StopSign, new Vector3(side * (hw + 0.55f), 0.2f, z - 4f), 0f, 2.8f, uniformScale: false);
                        }
                        if (_catalog.WreckedCar != null && rng.NextDouble() < 0.25)
                        {
                            PlacePrefab(parent, _catalog.WreckedCar, new Vector3(side * (hw + 1.55f), 0.22f, z + 12f),
                                side * 12f, 1.45f, uniformScale: false);
                        }
                    }
                    else
                    {
                        float h = 16f + (float)rng.NextDouble() * 24f;
                        SpawnBox(parent, $"FallbackBldg_{z}_{side}", new Vector3(side * (hw + 11f), h * 0.5f, z), new Vector3(11f, h, 18f), _skyscraperMaterial);
                    }
                }
            }

            BuildUrbanSkyline(parent, seed: 205, startDist: 36f, maxDist: 95f, baseY: 0f, stepZ: 34f, minH: 40f, maxH: 105f);
        }

        // =====================================================================
        // 3. PINE FOREST (Real Pine_1/2, CommonTree_1/2, Birch_1, Bushes, Ferns, Rocks)
        // =====================================================================
        private void BuildForestWorld(Transform parent)
        {
            Material grass = GetOrCreateRoadMaterial("grass");
            SpawnBox(parent, "ForestGround", new Vector3(0f, -0.08f, 360f), new Vector3(620f, 0.1f, 1020f), grass, false);

            var rng = new System.Random(303);
            float hw = GameCatalog.RoadHalfWidth;
            for (float z = -10f; z < 720f; z += 7.5f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    if (_catalog != null)
                    {
                        // Inner tall pines / trees
                        GameObject[] trees = { _catalog.Pine1, _catalog.Pine2, _catalog.CommonTree1, _catalog.CommonTree2, _catalog.Birch1 };
                        GameObject tree = trees[rng.Next(trees.Length)];
                        if (tree != null)
                        {
                            float tx = side * (hw + 2.4f + (float)rng.NextDouble() * 11f);
                            PlacePrefab(parent, tree, new Vector3(tx, 0f, z + (float)rng.NextDouble() * 3f),
                                (float)rng.NextDouble() * 360f, 7.5f + (float)rng.NextDouble() * 6.5f, uniformScale: false);
                        }
                        // Second deep treeline
                        GameObject tree2 = trees[rng.Next(trees.Length)];
                        if (tree2 != null)
                        {
                            float tx2 = side * (hw + 14f + (float)rng.NextDouble() * 18f);
                            PlacePrefab(parent, tree2, new Vector3(tx2, 0f, z + 3f),
                                (float)rng.NextDouble() * 360f, 9f + (float)rng.NextDouble() * 8f, uniformScale: false);
                        }
                        // Roadside undergrowth (ferns, grass clumps, bushes, rocks)
                        GameObject bush = rng.NextDouble() < 0.5 ? _catalog.BushCommon : _catalog.BushLarge;
                        if (bush != null && rng.NextDouble() < 0.75)
                        {
                            PlacePrefab(parent, bush, new Vector3(side * (hw + 1.1f + (float)rng.NextDouble() * 4f), 0f, z + 1.5f),
                                (float)rng.NextDouble() * 360f, 1.8f + (float)rng.NextDouble() * 1.4f, uniformScale: false);
                        }
                        GameObject groundFoliage = rng.NextDouble() < 0.5 ? _catalog.Fern1 : _catalog.GrassTall;
                        if (groundFoliage != null)
                        {
                            PlacePrefab(parent, groundFoliage, new Vector3(side * (hw + 0.6f + (float)rng.NextDouble() * 2.5f), 0f, z + 2.5f),
                                (float)rng.NextDouble() * 360f, 1.1f + (float)rng.NextDouble() * 0.6f, uniformScale: false);
                        }
                        if (_catalog.RockBig != null && rng.NextDouble() < 0.25)
                        {
                            PlacePrefab(parent, _catalog.RockBig, new Vector3(side * (hw + 1.6f + (float)rng.NextDouble() * 4f), 0f, z + 4f),
                                (float)rng.NextDouble() * 360f, 2.2f + (float)rng.NextDouble() * 1.5f, uniformScale: false);
                        }
                    }
                }
            }
        }

        // =====================================================================
        // 4. DESERT HIGHWAY (SandstoneMesa, Rocks, JerseyBarriers, Power Poles & Wires)
        // =====================================================================
        private void BuildDesertWorld(Transform parent)
        {
            Material sand = GetOrCreateRoadMaterial("sand");
            Material poleMat = MakeLitMat(new Color(0.36f, 0.26f, 0.18f), 0.12f);
            Material wireMat = MakeLitMat(new Color(0.12f, 0.12f, 0.14f), 0.35f);
            SpawnBox(parent, "DesertPlain", new Vector3(0f, -0.08f, 360f), new Vector3(1200f, 0.1f, 1020f), sand, false);

            float hw = GameCatalog.RoadHalfWidth;
            var rng = new System.Random(404);

            // Roadside highway barriers + wooden utility poles with catenary wires
            for (float z = -8f; z < 730f; z += 20f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    if (_catalog != null && _catalog.JerseyBarrier != null && ((int)z % 40 == 0))
                    {
                        PlacePrefab(parent, _catalog.JerseyBarrier, new Vector3(side * (hw + 0.15f), 0f, z), 0f, 1.0f, uniformScale: true);
                    }
                    float px = side * (hw + 3.2f);
                    SpawnBox(parent, $"Pole_{z}_{side}", new Vector3(px, 3.8f, z), new Vector3(0.24f, 7.6f, 0.24f), poleMat);
                    SpawnBox(parent, $"CrossArm_{z}_{side}", new Vector3(px, 7.2f, z), new Vector3(1.8f, 0.18f, 0.18f), poleMat);
                    if (z > -8f)
                    {
                        SpawnBox(parent, $"Wire_{z}_{side}", new Vector3(px, 6.85f, z - 10f), new Vector3(0.05f, 0.05f, 20f), wireMat, false);
                    }

                    if (_catalog != null)
                    {
                        if (_catalog.RockBig != null && rng.NextDouble() < 0.65)
                        {
                            PlacePrefab(parent, _catalog.RockBig, new Vector3(side * (hw + 5f + (float)rng.NextDouble() * 14f), 0f, z + 6f),
                                (float)rng.NextDouble() * 360f, 2.5f + (float)rng.NextDouble() * 2.5f, uniformScale: false);
                        }
                        if (_catalog.RockMedium1 != null && rng.NextDouble() < 0.7)
                        {
                            PlacePrefab(parent, _catalog.RockMedium1, new Vector3(side * (hw + 1.8f + (float)rng.NextDouble() * 5f), 0f, z + 11f),
                                (float)rng.NextDouble() * 360f, 1.1f + (float)rng.NextDouble() * 0.9f, uniformScale: false);
                        }
                        if (_catalog.DeadTree1 != null && rng.NextDouble() < 0.22)
                        {
                            PlacePrefab(parent, _catalog.DeadTree1, new Vector3(side * (hw + 4f + (float)rng.NextDouble() * 8f), 0f, z + 4f),
                                (float)rng.NextDouble() * 360f, 4.2f, uniformScale: false);
                        }
                        if (_catalog.WreckedCar != null && rng.NextDouble() < 0.18)
                        {
                            PlacePrefab(parent, _catalog.WreckedCar, new Vector3(side * (hw + 1.55f), 0f, z + 9f),
                                side * 24f, 1.45f, uniformScale: false);
                        }
                    }
                }
            }

            // Dramatic flanking Sandstone Mesas
            for (float z = 20f; z < 760f; z += 54f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    if (_catalog != null && _catalog.SandstoneMesa != null)
                    {
                        float dist = hw + 38f + (float)rng.NextDouble() * 52f;
                        PlacePrefab(parent, _catalog.SandstoneMesa, new Vector3(side * dist, 0f, z),
                            (float)rng.NextDouble() * 360f, 26f + (float)rng.NextDouble() * 34f, uniformScale: false);
                    }
                }
            }
        }

        // =====================================================================
        // 5. DEAD WOODS (DeadTree_1/2, TwistedTree_1, Gravestones & IronFence)
        // =====================================================================
        private void BuildDeadWoodsWorld(Transform parent)
        {
            Material deadGrass = GetOrCreateRoadMaterial("deadgrass");
            SpawnBox(parent, "DeadGround", new Vector3(0f, -0.08f, 360f), new Vector3(620f, 0.1f, 1020f), deadGrass, false);

            var rng = new System.Random(505);
            float hw = GameCatalog.RoadHalfWidth;
            for (float z = 0f; z < 700f; z += 8f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    if (_catalog != null)
                    {
                        // Continuous 4m wrought-iron cemetery fence along both road edges (step is 8m)
                        if (_catalog.IronFence != null)
                        {
                            PlacePrefab(parent, _catalog.IronFence, new Vector3(side * (hw + 0.55f), 0f, z), 90f, 1.0f, uniformScale: true);
                            PlacePrefab(parent, _catalog.IronFence, new Vector3(side * (hw + 0.55f), 0f, z + 4f), 90f, 1.0f, uniformScale: true);
                        }
                        if (_catalog.Gravestone != null && rng.NextDouble() < 0.72)
                        {
                            PlacePrefab(parent, _catalog.Gravestone, new Vector3(side * (hw + 2.4f + (float)rng.NextDouble() * 6f), 0f, z + 2f),
                                side * -90f + (float)(rng.NextDouble() * 18.0 - 9.0), 1.35f + (float)rng.NextDouble() * 0.45f, uniformScale: false);
                        }
                        GameObject[] deadTrees = { _catalog.DeadTree1, _catalog.DeadTree2, _catalog.TwistedTree1 };
                        GameObject dtMesh = deadTrees[rng.Next(deadTrees.Length)];
                        if (dtMesh != null)
                        {
                            PlacePrefab(parent, dtMesh, new Vector3(side * (hw + 3.8f + (float)rng.NextDouble() * 14f), 0f, z + 3f),
                                (float)rng.NextDouble() * 360f, 6.8f + (float)rng.NextDouble() * 5.2f, uniformScale: false);
                        }
                        if (_catalog.BushLarge != null && rng.NextDouble() < 0.4)
                        {
                            PlacePrefab(parent, _catalog.BushLarge, new Vector3(side * (hw + 1.5f + (float)rng.NextDouble() * 4f), 0f, z + 1f),
                                (float)rng.NextDouble() * 360f, 1.6f, uniformScale: false);
                        }
                    }
                }
            }
        }

        // =====================================================================
        // 6. FACTORY DISTRICT (factory.glb, factory_hall.glb, stacked containers, lamps)
        // =====================================================================
        private void BuildFactoryWorld(Transform parent)
        {
            Material concrete = GetOrCreateRoadMaterial("concrete");
            SpawnBox(parent, "YardFloor", new Vector3(0f, -0.08f, 360f), new Vector3(480f, 0.1f, 1020f), concrete, false);

            var rng = new System.Random(606);
            float hw = GameCatalog.RoadHalfWidth;
            for (float z = 12f; z < 690f; z += 34f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    if (_catalog != null)
                    {
                        GameObject hall = (rng.NextDouble() < 0.4 && _catalog.FactoryComplex != null)
                            ? _catalog.FactoryComplex
                            : _catalog.FactoryHall;
                        if (hall != null)
                        {
                            PlacePrefab(parent, hall, new Vector3(side * (hw + 13.5f), 0f, z),
                                side > 0 ? -90f : 90f, 14f + (float)rng.NextDouble() * 6f, uniformScale: false);
                        }

                        GameObject[] conts = { _catalog.ContainerOrange, _catalog.ContainerBlue, _catalog.ContainerGrey };
                        GameObject c0 = conts[rng.Next(conts.Length)];
                        if (c0 != null)
                        {
                            PlacePrefab(parent, c0, new Vector3(side * (hw + 2.6f), 0f, z + 12f),
                                (float)(rng.NextDouble() * 14.0 - 7.0), 2.7f, uniformScale: false);
                            if (rng.NextDouble() < 0.55)
                            {
                                GameObject c1 = conts[rng.Next(conts.Length)];
                                if (c1 != null)
                                {
                                    PlacePrefab(parent, c1, new Vector3(side * (hw + 2.6f), 2.68f, z + 12f),
                                        (float)(rng.NextDouble() * 10.0 - 5.0), 2.7f, uniformScale: false);
                                }
                            }
                        }
                        if (_catalog.Streetlight != null)
                        {
                            PlacePrefab(parent, _catalog.Streetlight, new Vector3(side * (hw + 0.65f), 0f, z + 6f),
                                side > 0 ? -90f : 90f, 6.8f, uniformScale: false);
                        }
                        if (_catalog.Bollard != null)
                        {
                            PlacePrefab(parent, _catalog.Bollard, new Vector3(side * (hw + 0.35f), 0f, z + 2f), 0f, 1.1f, uniformScale: false);
                        }
                        if (_catalog.WreckedCar != null && rng.NextDouble() < 0.3)
                        {
                            PlacePrefab(parent, _catalog.WreckedCar, new Vector3(side * (hw + 1.55f), 0f, z + 20f),
                                side * -14f, 1.45f, uniformScale: false);
                        }
                    }
                }
            }
        }

        private static GameObject PlacePrefab(Transform parent, GameObject prefab, Vector3 groundPos, float yawDeg, float targetHeightOrScale, bool uniformScale, bool snapBottomToGround = true)
        {
            if (prefab == null) return null;
            GameObject go = Instantiate(prefab, parent, false);
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            go.transform.localScale = Vector3.one;

            // Remove imported physics colliders so runtime projectiles don't hit static world props
            Collider[] cols = go.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++) Destroy(cols[i]);

            Renderer[] rends = go.GetComponentsInChildren<Renderer>(true);
            if (rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);

                float scale = uniformScale
                    ? targetHeightOrScale
                    : targetHeightOrScale / Mathf.Max(0.05f, b.size.y);
                go.transform.localScale = Vector3.one * scale;
                go.transform.position = snapBottomToGround
                    ? new Vector3(groundPos.x, groundPos.y - b.min.y * scale, groundPos.z)
                    : groundPos;
            }
            else
            {
                go.transform.position = groundPos;
                go.transform.localScale = Vector3.one * targetHeightOrScale;
            }
            return go;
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

        private void BuildSquadFlashlight()
        {
            var go = new GameObject("SquadFlashlight");
            go.transform.SetParent(transform, false);
            _flashlight = go.AddComponent<Light>();
            _flashlight.type = LightType.Spot;
            _flashlight.range = 46f;
            _flashlight.spotAngle = 56f;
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

            var rainRend = rainGo.GetComponent<ParticleSystemRenderer>();
            rainRend.sharedMaterial = CreateParticleMaterial(CreateRainStreakTexture());
            rainRend.renderMode = ParticleSystemRenderMode.Stretch;
            rainRend.lengthScale = 3.2f;
            rainRend.velocityScale = 0.08f;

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

            var moteRend = moteGo.GetComponent<ParticleSystemRenderer>();
            moteRend.sharedMaterial = CreateParticleMaterial(CreateRadialGlowTexture());
        }

        private static Material CreateParticleMaterial(Texture2D tex)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                            ?? Shader.Find("Universal Render Pipeline/Unlit");
            var mat = new Material(shader);
            mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.One);
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = 3000;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            return mat;
        }

        private static Texture2D CreateRainStreakTexture()
        {
            const int w = 16;
            const int h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                float vy = Mathf.Sin(v * Mathf.PI);
                for (int x = 0; x < w; x++)
                {
                    float u = Mathf.Abs((x / (float)(w - 1)) * 2f - 1f);
                    float a = Mathf.Clamp01(1f - u) * vy;
                    px[y * w + x] = new Color(1f, 1f, 1f, a * a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D CreateRadialGlowTexture()
        {
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x / (float)(size - 1)) * 2f - 1f;
                    float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                    float a = Mathf.Pow(1f - d, 1.8f);
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
