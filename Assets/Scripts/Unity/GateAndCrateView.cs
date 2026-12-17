using System.Collections.Generic;
using DeadTide.Core;
using UnityEngine;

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
            public TextMesh LeftText;
            public TextMesh RightText;
        }

        private sealed class CrateVisual
        {
            public GameObject Root;
            public MeshRenderer BoxRenderer;
            public MeshRenderer RingRenderer;
            public TextMesh Label;
            public Transform FloatingIcon;
        }

        private sealed class TokenVisual
        {
            public GameObject Root;
            public Transform Disc;
            public MeshRenderer Beam;
            public Transform Ring;
        }

        private readonly Dictionary<int, GateVisual> _gates = new Dictionary<int, GateVisual>();
        private readonly Dictionary<int, CrateVisual> _crates = new Dictionary<int, CrateVisual>();
        private readonly Dictionary<int, TokenVisual> _tokens = new Dictionary<int, TokenVisual>();

        private Shader _holoShader;
        private Shader _litShader;
        private Shader _unlitShader;

        public void Initialize()
        {
            _holoShader = Shader.Find(HoloGateShaderName) ?? Shader.Find("Universal Render Pipeline/Unlit");
            _litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        }

        public void ClearAll()
        {
            foreach (var g in _gates.Values) if (g.Root != null) Destroy(g.Root);
            foreach (var c in _crates.Values) if (c.Root != null) Destroy(c.Root);
            foreach (var t in _tokens.Values) if (t.Root != null) Destroy(t.Root);
            _gates.Clear();
            _crates.Clear();
            _tokens.Clear();
        }

        public void Sync(CombatSimulation sim, float time)
        {
            if (sim == null) return;
            SyncGates(sim);
            SyncCrates(sim, time);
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
                UpdatePanelVisual(vis.LeftRenderer, vis.LeftText, g.Left);
                UpdatePanelVisual(vis.RightRenderer, vis.RightText, g.Right);
            }

            RemoveStale(_gates, activeIds, v => v.Root);
        }

        private void UpdatePanelVisual(MeshRenderer mr, TextMesh tm, GatePanelState p)
        {
            Color fill = p.IsGood ? new Color(0.14f, 0.52f, 1.0f, 0.46f) : new Color(0.95f, 0.18f, 0.14f, 0.48f);
            Color edge = p.IsGood ? new Color(0.65f, 1.6f, 2.8f, 1f) : new Color(2.6f, 0.45f, 0.35f, 1f);
            Material m = mr.sharedMaterial;
            m.SetColor("_BaseColor", fill);
            m.SetColor("_EdgeColor", edge);
            m.SetFloat("_Boosted", p.Boosted ? 1f : 0f);
            m.SetFloat("_HitPulse", Mathf.Clamp01(p.FlashTimer * 8f));
            m.SetFloat("_Progress", p.Progress);
            tm.text = p.DisplayText;
        }

        private GateVisual CreateGateVisual(GateState g)
        {
            var root = new GameObject($"Gate_{g.Id}");
            root.transform.SetParent(transform, false);
            root.transform.position = new Vector3(0f, 0f, g.Z);

            var postMat = new Material(_litShader);
            postMat.SetColor("_BaseColor", new Color(0.18f, 0.22f, 0.30f));
            postMat.SetFloat("_Metallic", 0.5f);

            float[] postXs = { -GameCatalog.RoadHalfWidth + 0.1f, 0f, GameCatalog.RoadHalfWidth - 0.1f };
            for (int i = 0; i < postXs.Length; i++)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                p.transform.SetParent(root.transform, false);
                p.transform.localPosition = new Vector3(postXs[i], 1.7f, 0f);
                p.transform.localScale = new Vector3(0.16f, 3.4f, 0.16f);
                Destroy(p.GetComponent<Collider>());
                p.GetComponent<MeshRenderer>().sharedMaterial = postMat;
            }

            var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.transform.SetParent(root.transform, false);
            bar.transform.localPosition = new Vector3(0f, 3.46f, 0f);
            bar.transform.localScale = new Vector3(GameCatalog.RoadWidth, 0.18f, 0.22f);
            Destroy(bar.GetComponent<Collider>());
            bar.GetComponent<MeshRenderer>().sharedMaterial = postMat;

            var vis = new GateVisual { Root = root };
            CreateGatePanel(root.transform, g.Left.CenterX, out vis.LeftRenderer, out vis.LeftText);
            CreateGatePanel(root.transform, g.Right.CenterX, out vis.RightRenderer, out vis.RightText);
            return vis;
        }

        private void CreateGatePanel(Transform parent, float cx, out MeshRenderer mr, out TextMesh tm)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.transform.SetParent(parent, false);
            quad.transform.localPosition = new Vector3(cx, 2.55f, 0f);
            quad.transform.localScale = new Vector3(GameCatalog.RoadHalfWidth - 0.45f, 1.5f, 1f);
            Destroy(quad.GetComponent<Collider>());
            mr = quad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = new Material(_holoShader);

            var labelGo = new GameObject("GateNumber");
            labelGo.transform.SetParent(parent, false);
            labelGo.transform.localPosition = new Vector3(cx, 2.55f, -0.06f);
            tm = labelGo.AddComponent<TextMesh>();
            tm.alignment = TextAlignment.Center;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.fontSize = 68;
            tm.characterSize = 0.08f;
            tm.fontStyle = FontStyle.Bold;
            tm.color = Color.white;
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
                Color boxBase = c.IsMega ? new Color(0.95f, 0.72f, 0.14f) :
                    c.IsBlockColumnItem ? Color.Lerp(pCol, new Color(0.18f, 0.2f, 0.25f), 0.35f) :
                    new Color(0.48f, 0.31f, 0.16f);
                vis.BoxRenderer.sharedMaterial.SetColor("_BaseColor", Color.Lerp(boxBase, Color.white, Mathf.Clamp01(c.FlashTimer * 10f)));
                vis.Label.text = $"{def.ShortLabel}\n{Mathf.Max(0, Mathf.CeilToInt(c.Hp))}";

                if (vis.FloatingIcon != null)
                {
                    vis.FloatingIcon.localPosition = new Vector3(0f, c.Size * 0.85f + Mathf.Sin(time * 3.5f) * 0.12f, 0f);
                    vis.FloatingIcon.localRotation = Quaternion.Euler(14f, time * 110f, 0f);
                }
            }

            RemoveStale(_crates, activeIds, v => v.Root);
        }

        private CrateVisual CreateCrateVisual(CrateState c)
        {
            PowerUpDef def = GameCatalog.GetPowerUp(c.Loot);
            Color col = DeadTideApp.ToColor(def.Color);

            var root = new GameObject($"Crate_{c.Id}");
            root.transform.SetParent(transform, false);

            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.transform.SetParent(root.transform, false);
            box.transform.localScale = Vector3.one * c.Size;
            Destroy(box.GetComponent<Collider>());
            MeshRenderer boxMr = box.GetComponent<MeshRenderer>();
            boxMr.sharedMaterial = new Material(_litShader);

            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.transform.SetParent(root.transform, false);
            ring.transform.localPosition = new Vector3(0f, -c.Size * 0.48f, 0f);
            ring.transform.localScale = new Vector3(c.Size * 1.45f, 0.02f, c.Size * 1.45f);
            Destroy(ring.GetComponent<Collider>());
            MeshRenderer ringMr = ring.GetComponent<MeshRenderer>();
            ringMr.sharedMaterial = new Material(_unlitShader);

            var labelGo = new GameObject("CrateLabel");
            labelGo.transform.SetParent(root.transform, false);
            labelGo.transform.localPosition = new Vector3(0f, 0f, -c.Size * 0.52f);
            TextMesh tm = labelGo.AddComponent<TextMesh>();
            tm.alignment = TextAlignment.Center;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.fontSize = 44;
            tm.characterSize = 0.07f;
            tm.fontStyle = FontStyle.Bold;
            tm.color = Color.white;

            // Floating rotating 3D weapon / icon preview on top of crates (inspired by screenshots)
            Transform iconTf = null;
            if (c.Loot == PowerUpId.WeaponRocket || c.Loot == PowerUpId.WeaponShotgun || c.Loot == PowerUpId.WeaponFlamer || c.IsMega)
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
                icon.GetComponent<MeshRenderer>().sharedMaterial = iconMat;
                iconTf = icon.transform;
            }

            return new CrateVisual
            {
                Root = root,
                BoxRenderer = boxMr,
                RingRenderer = ringMr,
                Label = tm,
                FloatingIcon = iconTf
            };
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

            RemoveStale(_tokens, activeIds, v => v.Root);
        }

        private TokenVisual CreateTokenVisual(TokenState t)
        {
            Color col = DeadTideApp.ToColor(GameCatalog.GetPowerUp(t.Power).Color);
            var root = new GameObject($"Token_{t.Id}");
            root.transform.SetParent(transform, false);

            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.transform.SetParent(root.transform, false);
            disc.transform.localScale = new Vector3(1.1f, 0.08f, 1.1f);
            Destroy(disc.GetComponent<Collider>());
            var discMat = new Material(_litShader);
            discMat.SetColor("_BaseColor", col);
            discMat.EnableKeyword("_EMISSION");
            discMat.SetColor("_EmissionColor", col * 2.2f);
            disc.GetComponent<MeshRenderer>().sharedMaterial = discMat;

            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beam.transform.SetParent(root.transform, false);
            beam.transform.localPosition = new Vector3(0f, 3.5f, 0f);
            beam.transform.localScale = new Vector3(0.9f, 3.5f, 0.9f);
            Destroy(beam.GetComponent<Collider>());
            var beamMat = new Material(_unlitShader);
            beamMat.SetColor("_BaseColor", new Color(col.r, col.g, col.b, 0.22f));
            MeshRenderer beamMr = beam.GetComponent<MeshRenderer>();
            beamMr.sharedMaterial = beamMat;

            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.transform.SetParent(root.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            ring.transform.localScale = new Vector3(1.6f, 0.02f, 1.6f);
            Destroy(ring.GetComponent<Collider>());
            var ringMat = new Material(_unlitShader);
            ringMat.SetColor("_BaseColor", col);
            ring.GetComponent<MeshRenderer>().sharedMaterial = ringMat;

            return new TokenVisual { Root = root, Disc = disc.transform, Beam = beamMr, Ring = ring.transform };
        }

        private static void RemoveStale<T>(Dictionary<int, T> dict, HashSet<int> activeIds, System.Func<T, GameObject> getGo)
        {
            var toRemove = new List<int>();
            foreach (var kv in dict)
            {
                if (!activeIds.Contains(kv.Key))
                {
                    GameObject go = getGo(kv.Value);
                    if (go != null) Destroy(go);
                    toRemove.Add(kv.Key);
                }
            }
            for (int i = 0; i < toRemove.Count; i++) dict.Remove(toRemove[i]);
        }
    }
}
