using System.Collections.Generic;
using DeadTide.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace DeadTide.Unity
{
    public sealed class GateAndCrateView : MonoBehaviour
    {
        public const string HoloGateShaderName = "DeadTide/HoloGate";

        private sealed class GateVisual
        {
            public GameObject Root;
            public MeshRenderer LeftRenderer;
            public MeshRenderer RightRenderer;
            public Text LeftText;
            public Text RightText;
            public Transform LeftLabelTf;
            public Transform RightLabelTf;
            public readonly List<Material> OwnedMaterials = new List<Material>(2);
        }

        private sealed class CrateVisual
        {
            public GameObject Root;
            public Renderer[] BoxRenderers;
            public MeshRenderer RingRenderer;
            public Text Label;
            public Transform FloatingIcon;
            public Transform HaloRing;
            public Color BaseColor;
            public readonly List<Material> OwnedMaterials = new List<Material>(3);
        }

        private sealed class BarrelVisual
        {
            public GameObject Root;
            public Renderer[] Renderers;
            public MeshRenderer DangerRing;
            public Text Label;
            public readonly List<Material> OwnedMaterials = new List<Material>(2);
        }

        private sealed class TokenVisual
        {
            public GameObject Root;
            public Transform Disc;
            public MeshRenderer Beam;
            public Transform Ring;
            public readonly List<Material> OwnedMaterials = new List<Material>(3);
        }

        private readonly Dictionary<int, GateVisual> _gates = new Dictionary<int, GateVisual>();
        private readonly Dictionary<int, CrateVisual> _crates = new Dictionary<int, CrateVisual>();
        private readonly Dictionary<int, BarrelVisual> _barrels = new Dictionary<int, BarrelVisual>();
        private readonly Dictionary<int, TokenVisual> _tokens = new Dictionary<int, TokenVisual>();

        private DeadTideAssetCatalog _catalog;
        private Shader _holoShader;
        private Shader _litShader;
        private Shader _unlitShader;
        private Material _gatePostMat;
        private MaterialPropertyBlock _mpb;
        private Font _uiFont;

        public void Initialize()
        {
            _catalog = DeadTideAssetCatalog.LoadOrDefault();
            _holoShader = Shader.Find(HoloGateShaderName) ?? Shader.Find("Universal Render Pipeline/Unlit");
            _litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            _gatePostMat = new Material(_litShader);
            _gatePostMat.SetColor("_BaseColor", new Color(0.18f, 0.22f, 0.30f));
            _gatePostMat.SetFloat("_Metallic", 0.65f);
            _gatePostMat.SetFloat("_Smoothness", 0.55f);
            _mpb = new MaterialPropertyBlock();
            _uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private void OnDestroy()
        {
            ClearAll();
            if (_gatePostMat != null) Destroy(_gatePostMat);
        }

        public void ClearAll()
        {
            foreach (var g in _gates.Values) { DestroyOwnedMaterials(g.OwnedMaterials); if (g.Root != null) Destroy(g.Root); }
            foreach (var c in _crates.Values) { DestroyOwnedMaterials(c.OwnedMaterials); if (c.Root != null) Destroy(c.Root); }
            foreach (var b in _barrels.Values) { DestroyOwnedMaterials(b.OwnedMaterials); if (b.Root != null) Destroy(b.Root); }
            foreach (var t in _tokens.Values) { DestroyOwnedMaterials(t.OwnedMaterials); if (t.Root != null) Destroy(t.Root); }
            _gates.Clear();
            _crates.Clear();
            _barrels.Clear();
            _tokens.Clear();
        }

        public void Sync(CombatSimulation sim, float time)
        {
            if (sim == null) return;
            SyncGates(sim);
            SyncCrates(sim, time);
            SyncBarrels(sim, time);
            SyncTokens(sim, time);
        }

        private void SyncGates(CombatSimulation sim)
        {
            var activeIds = new HashSet<int>();
            for (int i = 0; i < sim.Gates.Count; i++)
            {
                GateState g = sim.Gates[i];
                activeIds.Add(g.Id);
                if (!_gates.TryGetValue(g.Id, out GateVisual vis))
                {
                    vis = CreateGateVisual(g);
                    _gates[g.Id] = vis;
                }

                vis.Root.SetActive(g.Fade > 0.01f);
                vis.Root.transform.position = new Vector3(0f, -(1f - g.Fade) * 4f, g.Z);
                UpdatePanelVisual(vis.LeftRenderer, vis.LeftText, vis.LeftLabelTf, g.Left);
                UpdatePanelVisual(vis.RightRenderer, vis.RightText, vis.RightLabelTf, g.Right);
            }

            RemoveStale(_gates, activeIds, v => v.Root, v => v.OwnedMaterials);
        }

        private void UpdatePanelVisual(MeshRenderer mr, Text txt, Transform labelTf, GatePanelState p)
        {
            Color fill = p.IsGood ? new Color(0.12f, 0.54f, 1.0f, 0.52f) : new Color(0.98f, 0.18f, 0.12f, 0.54f);
            Color edge = p.IsGood ? new Color(0.65f, 1.9f, 3.4f, 1f) : new Color(3.1f, 0.45f, 0.25f, 1f);
            float hitPulse = Mathf.Clamp01(p.FlashTimer * 8f);

            Material m = mr.sharedMaterial;
            m.SetColor("_BaseColor", fill);
            m.SetColor("_EdgeColor", edge);
            m.SetFloat("_Boosted", p.Boosted ? 1f : 0f);
            m.SetFloat("_HitPulse", hitPulse);
            m.SetFloat("_Progress", p.Progress);

            txt.text = p.DisplayText;
            txt.color = p.Boosted ? new Color(1f, 0.90f, 0.35f) : Color.white;
            if (labelTf != null)
            {
                float punch = 1f + hitPulse * 0.16f;
                labelTf.localScale = Vector3.one * (0.0155f * punch);
            }
        }

        private GateVisual CreateGateVisual(GateState g)
        {
            var root = new GameObject($"Gate_{g.Id}");
            root.transform.SetParent(transform, false);
            root.transform.position = new Vector3(0f, 0f, g.Z);

            float[] postXs = { -GameCatalog.RoadHalfWidth + 0.18f, 0f, GameCatalog.RoadHalfWidth - 0.18f };
            for (int i = 0; i < postXs.Length; i++)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                p.transform.SetParent(root.transform, false);
                p.transform.localPosition = new Vector3(postXs[i], 1.85f, 0f);
                p.transform.localScale = new Vector3(0.20f, 3.7f, 0.22f);
                Destroy(p.GetComponent<Collider>());
                p.GetComponent<MeshRenderer>().sharedMaterial = _gatePostMat;
            }

            var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.transform.SetParent(root.transform, false);
            bar.transform.localPosition = new Vector3(0f, 3.75f, 0f);
            bar.transform.localScale = new Vector3(GameCatalog.RoadWidth, 0.22f, 0.26f);
            Destroy(bar.GetComponent<Collider>());
            bar.GetComponent<MeshRenderer>().sharedMaterial = _gatePostMat;

            var vis = new GateVisual { Root = root };
            CreateGatePanel(root.transform, g.Left.CenterX, vis.OwnedMaterials, out vis.LeftRenderer, out vis.LeftText, out vis.LeftLabelTf);
            CreateGatePanel(root.transform, g.Right.CenterX, vis.OwnedMaterials, out vis.RightRenderer, out vis.RightText, out vis.RightLabelTf);
            return vis;
        }

        private void CreateGatePanel(Transform parent, float cx, List<Material> ownedMats, out MeshRenderer mr, out Text txt, out Transform labelTf)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.transform.SetParent(parent, false);
            quad.transform.localPosition = new Vector3(cx, 2.48f, 0f);
            quad.transform.localScale = new Vector3(GameCatalog.RoadHalfWidth - 0.55f, 2.0f, 1f);
            Destroy(quad.GetComponent<Collider>());
            mr = quad.GetComponent<MeshRenderer>();
            var mat = new Material(_holoShader);
            ownedMats.Add(mat);
            mr.sharedMaterial = mat;

            txt = CreateWorldText(parent, "GateNumber", new Vector3(cx, 2.52f, -0.09f), 0.0155f, 118, new Vector2(360f, 180f), out labelTf);
        }

        private void SyncCrates(CombatSimulation sim, float time)
        {
            var activeIds = new HashSet<int>();
            for (int i = 0; i < sim.Crates.Count; i++)
            {
                CrateState c = sim.Crates[i];
                if (c.Dead) continue;
                activeIds.Add(c.Id);
                if (!_crates.TryGetValue(c.Id, out CrateVisual vis))
                {
                    vis = CreateCrateVisual(c);
                    _crates[c.Id] = vis;
                }

                float yOffset = c.IsBlockColumnItem ? -(1f - c.RiseProgress) * c.Size : 0f;
                vis.Root.transform.position = new Vector3(c.X, c.Y + yOffset, c.Z);
                PowerUpDef def = GameCatalog.GetPowerUp(c.Loot);
                Color pCol = DeadTideApp.ToColor(def.Color);

                vis.RingRenderer.sharedMaterial.SetColor("_BaseColor", pCol);
                float flash = Mathf.Clamp01(c.FlashTimer * 10f);
                if (flash > 0.01f && vis.BoxRenderers != null)
                {
                    _mpb.Clear();
                    _mpb.SetColor("_EmissionColor", Color.white * (flash * 1.4f));
                    for (int r = 0; r < vis.BoxRenderers.Length; r++) vis.BoxRenderers[r].SetPropertyBlock(_mpb);
                }
                else if (vis.BoxRenderers != null)
                {
                    _mpb.Clear();
                    for (int r = 0; r < vis.BoxRenderers.Length; r++) vis.BoxRenderers[r].SetPropertyBlock(_mpb);
                }

                vis.Label.text = $"{def.ShortLabel}\n{Mathf.Max(0, Mathf.CeilToInt(c.Hp))}";

                if (vis.FloatingIcon != null)
                {
                    vis.FloatingIcon.localPosition = new Vector3(0f, c.Size * 1.05f + Mathf.Sin(time * 3.5f) * 0.14f, 0f);
                    vis.FloatingIcon.localRotation = Quaternion.Euler(12f, time * 105f, 8f);
                }
                if (vis.HaloRing != null)
                {
                    vis.HaloRing.localRotation = Quaternion.Euler(78f, time * 90f, 0f);
                }
            }

            RemoveStale(_crates, activeIds, v => v.Root, v => v.OwnedMaterials);
        }

        private CrateVisual CreateCrateVisual(CrateState c)
        {
            PowerUpDef def = GameCatalog.GetPowerUp(c.Loot);
            Color col = DeadTideApp.ToColor(def.Color);

            var root = new GameObject($"Crate_{c.Id}");
            root.transform.SetParent(transform, false);
            var ownedMats = new List<Material>(4);

            GameObject prefab = c.IsMega ? _catalog?.MegaCache : _catalog?.SupplyCrate;
            Renderer[] rends;
            if (prefab != null)
            {
                GameObject meshObj = Instantiate(prefab, root.transform, false);
                meshObj.transform.localPosition = new Vector3(0f, -c.Size * 0.5f, 0f);
                meshObj.transform.localScale = Vector3.one * c.Size;
                Collider[] cols = meshObj.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < cols.Length; i++) Destroy(cols[i]);
                rends = meshObj.GetComponentsInChildren<Renderer>(true);
            }
            else
            {
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.transform.SetParent(root.transform, false);
                box.transform.localScale = Vector3.one * c.Size;
                Destroy(box.GetComponent<Collider>());
                MeshRenderer boxMr = box.GetComponent<MeshRenderer>();
                var boxMat = new Material(_litShader);
                boxMat.SetColor("_BaseColor", c.IsMega ? new Color(0.95f, 0.72f, 0.14f) : new Color(0.48f, 0.31f, 0.16f));
                ownedMats.Add(boxMat);
                boxMr.sharedMaterial = boxMat;
                rends = new Renderer[] { boxMr };
            }

            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.transform.SetParent(root.transform, false);
            ring.transform.localPosition = new Vector3(0f, -c.Size * 0.48f, 0f);
            ring.transform.localScale = new Vector3(c.Size * 1.55f, 0.02f, c.Size * 1.55f);
            Destroy(ring.GetComponent<Collider>());
            MeshRenderer ringMr = ring.GetComponent<MeshRenderer>();
            var ringMat = new Material(_unlitShader);
            ringMat.SetColor("_BaseColor", col);
            ownedMats.Add(ringMat);
            ringMr.sharedMaterial = ringMat;

            Text txt = CreateWorldText(root.transform, "CrateLabel", new Vector3(0f, 0.08f, -c.Size * 0.58f),
                0.0085f, 52, new Vector2(240f, 150f), out _);

            // Real 3D Weapon Pickup Mesh + Glowing Halo spinning above weapon / MEGA crates
            Transform iconTf = null;
            Transform haloTf = null;
            GameObject weaponPrefab = _catalog != null ? _catalog.GetCrateWeaponPrefab(c.Loot, c.IsMega) : null;
            if (weaponPrefab != null)
            {
                GameObject wGo = Instantiate(weaponPrefab, root.transform, false);
                wGo.name = "FloatingWeaponMesh";
                wGo.transform.localScale = Vector3.one * 1.15f;
                Collider[] wCols = wGo.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < wCols.Length; i++) Destroy(wCols[i]);
                iconTf = wGo.transform;

                var halo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                halo.name = "WeaponHaloRing";
                halo.transform.SetParent(root.transform, false);
                halo.transform.localPosition = new Vector3(0f, c.Size * 1.05f, 0f);
                halo.transform.localScale = new Vector3(1.1f, 0.02f, 1.1f);
                Destroy(halo.GetComponent<Collider>());
                var haloMat = CreateTranslucentUnlitMat(new Color(col.r * 1.4f, col.g * 1.4f, col.b * 1.4f, 0.45f));
                ownedMats.Add(haloMat);
                halo.GetComponent<MeshRenderer>().sharedMaterial = haloMat;
                haloTf = halo.transform;
            }
            else if (c.Loot == PowerUpId.WeaponRocket || c.Loot == PowerUpId.WeaponShotgun || c.Loot == PowerUpId.WeaponFlamer || c.IsMega)
            {
                var icon = GameObject.CreatePrimitive(PrimitiveType.Cube);
                icon.name = "FloatingWeaponPreview";
                icon.transform.SetParent(root.transform, false);
                icon.transform.localScale = new Vector3(0.24f, 0.28f, 1.05f);
                Destroy(icon.GetComponent<Collider>());
                var iconMat = new Material(_litShader);
                iconMat.SetColor("_BaseColor", col);
                iconMat.EnableKeyword("_EMISSION");
                iconMat.SetColor("_EmissionColor", col * 1.8f);
                ownedMats.Add(iconMat);
                icon.GetComponent<MeshRenderer>().sharedMaterial = iconMat;
                iconTf = icon.transform;
            }

            var cv = new CrateVisual
            {
                Root = root,
                BoxRenderers = rends,
                RingRenderer = ringMr,
                Label = txt,
                FloatingIcon = iconTf,
                HaloRing = haloTf,
                BaseColor = col
            };
            cv.OwnedMaterials.AddRange(ownedMats);
            return cv;
        }

        private void SyncBarrels(CombatSimulation sim, float time)
        {
            var activeIds = new HashSet<int>();
            for (int i = 0; i < sim.Barrels.Count; i++)
            {
                BarrelState b = sim.Barrels[i];
                if (b.Dead) continue;
                activeIds.Add(b.Id);
                if (!_barrels.TryGetValue(b.Id, out BarrelVisual vis))
                {
                    vis = CreateBarrelVisual(b);
                    _barrels[b.Id] = vis;
                }

                vis.Root.transform.position = new Vector3(b.X, 0f, b.Z);
                float pulse = 1f + Mathf.Sin(time * 7f + b.Id) * 0.10f;
                vis.DangerRing.transform.localScale = new Vector3(2.2f * pulse, 0.015f, 2.2f * pulse);
                vis.Label.text = "TNT";

                float flash = Mathf.Clamp01(b.FlashTimer * 10f);
                if (vis.Renderers != null)
                {
                    _mpb.Clear();
                    if (flash > 0.01f) _mpb.SetColor("_EmissionColor", new Color(1f, 0.65f, 0.2f) * (flash * 2.2f));
                    for (int r = 0; r < vis.Renderers.Length; r++) vis.Renderers[r].SetPropertyBlock(_mpb);
                }
            }

            RemoveStale(_barrels, activeIds, v => v.Root, v => v.OwnedMaterials);
        }

        private BarrelVisual CreateBarrelVisual(BarrelState b)
        {
            var root = new GameObject($"Barrel_{b.Id}");
            root.transform.SetParent(transform, false);
            var ownedMats = new List<Material>(2);

            Renderer[] rends;
            if (_catalog != null && _catalog.ExplosiveBarrel != null)
            {
                GameObject drum = Instantiate(_catalog.ExplosiveBarrel, root.transform, false);
                drum.transform.localRotation = Quaternion.Euler(0f, (b.Id * 53) % 360, 0f);
                drum.transform.localScale = Vector3.one * 1.15f;
                Collider[] cols = drum.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < cols.Length; i++) Destroy(cols[i]);
                rends = drum.GetComponentsInChildren<Renderer>(true);
            }
            else
            {
                var cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cyl.transform.SetParent(root.transform, false);
                cyl.transform.localPosition = new Vector3(0f, 0.65f, 0f);
                cyl.transform.localScale = new Vector3(0.9f, 0.65f, 0.9f);
                Destroy(cyl.GetComponent<Collider>());
                var mat = new Material(_litShader);
                mat.SetColor("_BaseColor", new Color(0.90f, 0.14f, 0.10f));
                ownedMats.Add(mat);
                MeshRenderer mr = cyl.GetComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                rends = new Renderer[] { mr };
            }

            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.transform.SetParent(root.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            ring.transform.localScale = new Vector3(2.2f, 0.015f, 2.2f);
            Destroy(ring.GetComponent<Collider>());
            MeshRenderer ringMr = ring.GetComponent<MeshRenderer>();
            var dMat = CreateTranslucentUnlitMat(new Color(1.0f, 0.34f, 0.08f, 0.48f));
            ownedMats.Add(dMat);
            ringMr.sharedMaterial = dMat;

            Text lbl = CreateWorldText(root.transform, "BarrelTag", new Vector3(0f, 1.72f, 0f), 0.0085f, 52, new Vector2(180f, 80f), out _);
            lbl.color = new Color(1f, 0.85f, 0.25f);

            var bv = new BarrelVisual { Root = root, Renderers = rends, DangerRing = ringMr, Label = lbl };
            bv.OwnedMaterials.AddRange(ownedMats);
            return bv;
        }

        private void SyncTokens(CombatSimulation sim, float time)
        {
            var activeIds = new HashSet<int>();
            for (int i = 0; i < sim.Tokens.Count; i++)
            {
                TokenState t = sim.Tokens[i];
                if (t.Dead) continue;
                activeIds.Add(t.Id);
                if (!_tokens.TryGetValue(t.Id, out TokenVisual vis))
                {
                    vis = CreateTokenVisual(t);
                    _tokens[t.Id] = vis;
                }
                vis.Root.transform.position = new Vector3(t.X, 0f, t.Z);
                vis.Disc.localPosition = new Vector3(0f, 1.25f + Mathf.Sin(time * 3f + t.Phase) * 0.14f, 0f);
                vis.Disc.localRotation = Quaternion.Euler(90f, time * 140f, 0f);
                float pulse = 1f + Mathf.Sin(time * 5f + t.Phase) * 0.1f;
                vis.Ring.localScale = new Vector3(1.6f * pulse, 0.02f, 1.6f * pulse);
            }

            RemoveStale(_tokens, activeIds, v => v.Root, v => v.OwnedMaterials);
        }

        private TokenVisual CreateTokenVisual(TokenState t)
        {
            PowerUpDef def = GameCatalog.GetPowerUp(t.Power);
            Color col = DeadTideApp.ToColor(def.Color);
            var root = new GameObject($"Token_{t.Id}");
            root.transform.SetParent(transform, false);
            var ownedMats = new List<Material>(3);

            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.transform.SetParent(root.transform, false);
            disc.transform.localScale = new Vector3(1.1f, 0.08f, 1.1f);
            Destroy(disc.GetComponent<Collider>());
            var discMat = new Material(_litShader);
            discMat.SetColor("_BaseColor", col);
            discMat.EnableKeyword("_EMISSION");
            discMat.SetColor("_EmissionColor", col * 2.2f);
            ownedMats.Add(discMat);
            disc.GetComponent<MeshRenderer>().sharedMaterial = discMat;

            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beam.transform.SetParent(root.transform, false);
            beam.transform.localPosition = new Vector3(0f, 3.5f, 0f);
            beam.transform.localScale = new Vector3(0.9f, 3.5f, 0.9f);
            Destroy(beam.GetComponent<Collider>());
            MeshRenderer beamMr = beam.GetComponent<MeshRenderer>();
            var beamMat = CreateTranslucentUnlitMat(new Color(col.r, col.g, col.b, 0.24f));
            ownedMats.Add(beamMat);
            beamMr.sharedMaterial = beamMat;

            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.transform.SetParent(root.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            ring.transform.localScale = new Vector3(1.6f, 0.02f, 1.6f);
            Destroy(ring.GetComponent<Collider>());
            var ringMat = CreateTranslucentUnlitMat(new Color(col.r, col.g, col.b, 0.55f));
            ownedMats.Add(ringMat);
            ring.GetComponent<MeshRenderer>().sharedMaterial = ringMat;

            Text lbl = CreateWorldText(root.transform, "TokenLabel", new Vector3(0f, 2.35f, 0f), 0.0085f, 44, new Vector2(260f, 90f), out _);
            lbl.text = def.ShortLabel;
            lbl.color = col;

            var tv = new TokenVisual { Root = root, Disc = disc.transform, Beam = beamMr, Ring = ring.transform };
            tv.OwnedMaterials.AddRange(ownedMats);
            return tv;
        }

        private Material CreateTranslucentUnlitMat(Color col)
        {
            var mat = new Material(_unlitShader);
            mat.SetFloat("_Surface", 1f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.One);
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = 3000;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetColor("_BaseColor", col);
            return mat;
        }

        private Text CreateWorldText(Transform parent, string name, Vector3 localPos, float worldScale, int fontSize, Vector2 sizeDelta, out Transform canvasTf)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = Vector3.one * worldScale;
            canvasTf = go.transform;

            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 5;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = sizeDelta;

            var textGo = new GameObject("Text");
            textGo.transform.SetParent(go.transform, false);
            RectTransform trt = textGo.AddComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;

            Text t = textGo.AddComponent<Text>();
            t.font = _uiFont;
            t.fontSize = fontSize;
            t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = Color.white;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;

            var outline = textGo.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.96f);
            outline.effectDistance = new Vector2(4f, -4f);

            var shadow = textGo.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            shadow.effectDistance = new Vector2(3f, -5f);

            return t;
        }

        private static void DestroyOwnedMaterials(List<Material> mats)
        {
            if (mats == null) return;
            for (int i = 0; i < mats.Count; i++)
            {
                if (mats[i] != null) Destroy(mats[i]);
            }
            mats.Clear();
        }

        private static void RemoveStale<T>(Dictionary<int, T> dict, HashSet<int> activeIds, System.Func<T, GameObject> getGo, System.Func<T, List<Material>> getMats)
        {
            var toRemove = new List<int>();
            foreach (var kv in dict)
            {
                if (!activeIds.Contains(kv.Key))
                {
                    DestroyOwnedMaterials(getMats(kv.Value));
                    GameObject go = getGo(kv.Value);
                    if (go != null) Destroy(go);
                    toRemove.Add(kv.Key);
                }
            }
            for (int i = 0; i < toRemove.Count; i++) dict.Remove(toRemove[i]);
        }
    }
}
