using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using DeadTide.Core;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;

namespace DeadTide.Unity
{
    public sealed class CrowdRenderer : MonoBehaviour
    {
        public const string CrowdShaderName = "DeadTide/CrowdVAT";
        public const string MoltenShaderName = "DeadTide/MoltenBoss";
        public const string MagmaVortexShaderName = "DeadTide/MagmaVortex";

        private sealed class GpuVatAsset
        {
            public DecodedVatModel Data;
            public Mesh Mesh;
            public Material Material;
            public Texture2D PosTex;
            public Texture2D NormTex;
            public Texture2D AlbedoTex;
            public Texture2D NormalMapTex;
            public float ModelScale;
        }

        private readonly Dictionary<string, GpuVatAsset> _models = new Dictionary<string, GpuVatAsset>(StringComparer.Ordinal);
        private readonly HashSet<string> _loadingModels = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<Mesh>> _gibMeshes = new Dictionary<string, List<Mesh>>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<(Matrix4x4 mat, Vector4 anim, Vector4 fx, Vector4 tint)>> _soldierBatches = new Dictionary<string, List<(Matrix4x4, Vector4, Vector4, Vector4)>>(4);
        private readonly Dictionary<string, List<(Matrix4x4 mat, Vector4 anim, Vector4 fx, Vector4 tint)>> _zombieBatches = new Dictionary<string, List<(Matrix4x4, Vector4, Vector4, Vector4)>>(16);
        private readonly List<Matrix4x4> _matrixBuf = new List<Matrix4x4>(1024);
        private readonly List<Vector4> _animBuf = new List<Vector4>(1024);
        private readonly List<Vector4> _blendBuf = new List<Vector4>(1024);
        private readonly List<Vector4> _fxBuf = new List<Vector4>(1024);
        private readonly List<Vector4> _tintBuf = new List<Vector4>(1024);

        private DeadTideAssetCatalog _catalog;
        private MaterialPropertyBlock _mpb;
        private Shader _crowdShader;
        private Shader _moltenShader;
        private Shader _vortexShader;

        private GameObject _magmaTitanRoot;
        private Material _magmaTitanMat;
        private Material _magmaVortexMat;
        private Material _magmaPoolMat;
        private GameObject _magmaVortexGo;
        private Light _magmaLight;
        private Transform _magmaHead;
        private Transform _magmaJaw;
        private Transform _magmaTail;
        private Transform[] _magmaArms = Array.Empty<Transform>();
        private Transform[] _magmaLegs = Array.Empty<Transform>();

        private Mesh _fallbackCharacterMesh;
        private Material _fallbackMaterial;

        public bool IsReady { get; private set; }

        public void Initialize()
        {
            _catalog = DeadTideAssetCatalog.LoadOrDefault();
            _mpb = new MaterialPropertyBlock();
            _crowdShader = Shader.Find(CrowdShaderName) ?? Shader.Find("Universal Render Pipeline/Lit");
            _moltenShader = Shader.Find(MoltenShaderName) ?? Shader.Find("Universal Render Pipeline/Lit");
            _vortexShader = Shader.Find(MagmaVortexShaderName) ?? Shader.Find("Universal Render Pipeline/Unlit");

            _fallbackCharacterMesh = BuildFallbackCapsuleMesh();
            _fallbackMaterial = new Material(_crowdShader) { enableInstancing = true };
            _fallbackMaterial.SetFloat("_HasVat", 0f);
            _fallbackMaterial.SetFloat("_HasBaseMap", 0f);

            BuildMagmaTitanModel();
            StartCoroutine(PreloadCoreModelsCoroutine());
        }

        public void EnsureModelLoaded(string modelName)
        {
            if (string.IsNullOrEmpty(modelName) || modelName == "magmatitan") return;
            if (_models.ContainsKey(modelName) || _loadingModels.Contains(modelName)) return;
            StartCoroutine(LoadSingleModelCoroutine(modelName));
        }

        public List<Mesh> GetGibMeshes(string modelName)
        {
            if (_gibMeshes.TryGetValue(modelName, out var cached)) return cached;
            return _gibMeshes.TryGetValue("wwzombie", out var fallback) ? fallback : null;
        }

        public void RenderFrame(CombatSimulation sim, float time)
        {
            if (sim == null) return;

            float goreVal = sim.Save.GoreEnabled ? 1f : 0f;
            float freezeVal = sim.PowerRemaining(PowerUpId.Freeze) > 0f ? 1f : 0f;
            Color rimCol = DeadTideApp.ToColor(sim.CurrentMap.AmbientSky);
            float rimStrength = sim.CameraMode == CameraViewMode.FirstPersonBoss ? 0.35f : 0.90f;

            foreach (var kv in _models)
            {
                GpuVatAsset asset = kv.Value;
                if (asset.Material == null) continue;
                asset.Material.SetFloat("_GoreEnabled", goreVal);
                asset.Material.SetFloat("_FreezeAmount", freezeVal);
                asset.Material.SetColor("_RimColor", rimCol);
                asset.Material.SetFloat("_RimStrength", rimStrength);
                if (kv.Key == "soldier2")
                {
                    asset.Material.SetFloat("_TintUvHalf", 1f);
                    asset.Material.SetFloat("_TintStrength", sim.Save.TacticalBlueSquad ? 0.16f : 0.72f);
                }
                else if (kv.Key == "vanguard")
                {
                    asset.Material.SetFloat("_TintUvHalf", 0f);
                    asset.Material.SetFloat("_TintStrength", sim.Save.TacticalBlueSquad ? 0.62f : 0.55f);
                }
                else
                {
                    asset.Material.SetFloat("_TintUvHalf", 0f);
                    asset.Material.SetFloat("_TintStrength", 0f);
                }
            }
            if (_fallbackMaterial != null)
            {
                _fallbackMaterial.SetFloat("_GoreEnabled", goreVal);
                _fallbackMaterial.SetFloat("_FreezeAmount", freezeVal);
                _fallbackMaterial.SetColor("_RimColor", rimCol);
            }

            foreach (var kv in _soldierBatches) kv.Value.Clear();
            foreach (var kv in _zombieBatches) kv.Value.Clear();

            // 1. Soldiers + Hero
            string squadModelName = _models.ContainsKey("soldier2") ? "soldier2" : "soldier";
            int activeGunPart = GameCatalog.GetWeapon(sim.ActiveWeapon).PartIndex;
            bool running = sim.SquadVelocity > 0.2f;

            for (int i = 0; i < sim.Soldiers.Count; i++)
            {
                SoldierState s = sim.Soldiers[i];
                string mName = (s.IsLeader && _models.ContainsKey("vanguard")) ? "vanguard" : squadModelName;
                int gunPart = s.IsLeader ? 2 : activeGunPart;
                float worldScale = (s.IsLeader ? 1.56f : 1.32f) * Mathf.Clamp01(s.PopScale);
                float sx = Mathf.Clamp(sim.SquadX + s.OffsetX, -GameCatalog.RoadHalfWidth + 0.3f, GameCatalog.RoadHalfWidth - 0.3f);
                float sz = sim.SquadZ + s.OffsetZ;
                float yaw = s.IsLeader && sim.Phase == GamePhase.BossFight ? sim.AimYaw * Mathf.Rad2Deg : 0f;

                var matrix = Matrix4x4.TRS(new Vector3(sx, 0f, sz), Quaternion.Euler(0f, yaw, 0f), Vector3.one * worldScale);
                Vector4 anim = EvaluateClip(_models.TryGetValue(mName, out var sa) ? sa.Data : null,
                    running ? "run" : "walk", s.AnimPhase * 0.12f);
                Vector4 fx = new Vector4(gunPart, 0f, 0f, 0f);
                Color uCol = DeadTideApp.ToColor(s.UniformColor);

                if (!_soldierBatches.TryGetValue(mName, out var list))
                {
                    list = new List<(Matrix4x4, Vector4, Vector4, Vector4)>(256);
                    _soldierBatches[mName] = list;
                }
                list.Add((matrix, anim, fx, new Vector4(uCol.r, uCol.g, uCol.b, 1f)));
            }

            if (sim.HeroAlly != null && !sim.HeroAlly.Down)
            {
                string hm = _models.ContainsKey("vanguard") ? "vanguard" : squadModelName;
                var matrix = Matrix4x4.TRS(
                    new Vector3(sim.HeroAlly.X, sim.HeroAlly.Y, sim.HeroAlly.Z),
                    Quaternion.Euler(0f, sim.HeroAlly.AimYaw * Mathf.Rad2Deg, 0f),
                    Vector3.one * 1.72f);
                Vector4 anim = EvaluateClip(_models.TryGetValue(hm, out var ha) ? ha.Data : null,
                    sim.HeroAlly.Jumping ? "run" : "walk", time);
                if (!_soldierBatches.TryGetValue(hm, out var list))
                {
                    list = new List<(Matrix4x4, Vector4, Vector4, Vector4)>(256);
                    _soldierBatches[hm] = list;
                }
                list.Add((matrix, anim, new Vector4(2f, sim.HeroAlly.FlashTimer * 3f, 0f, 0f), new Vector4(1f, 0.78f, 0.2f, 1f)));
            }

            foreach (var kv in _soldierBatches)
            {
                DrawModelBatch(kv.Key, kv.Value);
            }

            // 2. Zombies + Bosses
            bool showMagmaTitan = false;
            for (int i = 0; i < sim.Zombies.Count; i++)
            {
                ZombieState z = sim.Zombies[i];
                if (z.Kind == ZombieKind.Boss && z.BossDef != null && z.BossDef.IsMoltenKaiju)
                {
                    showMagmaTitan = !z.IsDying || z.DyingTimer < 1.5f;
                    UpdateMagmaTitanTransform(z, sim, time);
                    continue;
                }

                EnsureModelLoaded(z.ModelName);
                string mName = _models.ContainsKey(z.ModelName) ? z.ModelName : (_models.ContainsKey("wwzombie") ? "wwzombie" : "fallback");
                float mScale = _models.TryGetValue(mName, out var za) ? za.ModelScale : 1f;
                float finalScale = 1.38f * z.Scale * mScale;

                if (z.IsDying && z.DyingTimer > 0.1f && z.Kind == ZombieKind.Walker && !z.IsFlying)
                {
                    finalScale *= Mathf.Clamp01(1f - Mathf.Max(0f, z.DyingTimer - 1.4f));
                }
                if (finalScale <= 0.02f) continue;

                float pitch = z.IsFlying ? z.DyingTimer * z.FlySpin * Mathf.Rad2Deg : 0f;
                float hopY = z.IsHopping && !z.IsDying ? Mathf.Abs(Mathf.Sin(z.AnimPhase * 1.4f)) * 0.45f * z.Scale : 0f;
                float tiltZ = z.IsHopping ? 9f * Mathf.Sin(z.AnimPhase * 1.4f) : 0f;
                var rot = Quaternion.Euler(pitch, 180f - z.Yaw * Mathf.Rad2Deg, tiltZ);
                var matrix = Matrix4x4.TRS(new Vector3(z.X, z.Y + hopY, z.Z), rot, Vector3.one * finalScale);

                string clip = z.IsDying ? "death"
                    : (z.Kind == ZombieKind.Boss && !z.HasFinishedOpeningRoar) ? "roar"
                    : z.HitTimer > 0.05f ? "hit"
                    : z.IsAttacking ? "punch"
                    : (z.BaseSpeed > 1.8f ? "run" : "walk");
                float clipTime = z.IsDying ? z.DyingTimer : z.AnimPhase * 0.14f;
                Vector4 anim = EvaluateClip(za?.Data, clip, clipTime);

                float hitOrChar = z.FlashTimer > 0f ? Mathf.Clamp01(z.FlashTimer * 12f) : -z.CharAmount;
                int sevMask = sim.Save.GoreEnabled ? (int)z.SeveredMask : 0;
                Vector4 fx = new Vector4(0f, hitOrChar, sevMask, z.GoreAmount);
                Color tc = DeadTideApp.ToColor(z.TintColor);

                if (!_zombieBatches.TryGetValue(mName, out var zList))
                {
                    zList = new List<(Matrix4x4, Vector4, Vector4, Vector4)>(256);
                    _zombieBatches[mName] = zList;
                }
                zList.Add((matrix, anim, fx, new Vector4(tc.r, tc.g, tc.b, 1f)));
            }

            if (_magmaTitanRoot != null)
            {
                _magmaTitanRoot.SetActive(showMagmaTitan);
            }

            foreach (var kv in _zombieBatches)
            {
                DrawModelBatch(kv.Key, kv.Value);
            }
        }

        private void DrawModelBatch(string modelName, List<(Matrix4x4 mat, Vector4 anim, Vector4 fx, Vector4 tint)> items)
        {
            if (items.Count == 0) return;
            Mesh mesh = _fallbackCharacterMesh;
            Material mat = _fallbackMaterial;
            if (_models.TryGetValue(modelName, out var asset) && asset.Mesh != null && asset.Material != null)
            {
                mesh = asset.Mesh;
                mat = asset.Material;
            }

            const int batchMax = 1023;
            for (int offset = 0; offset < items.Count; offset += batchMax)
            {
                int count = Mathf.Min(batchMax, items.Count - offset);
                _matrixBuf.Clear();
                _animBuf.Clear();
                _blendBuf.Clear();
                _fxBuf.Clear();
                _tintBuf.Clear();

                for (int i = 0; i < count; i++)
                {
                    var item = items[offset + i];
                    _matrixBuf.Add(item.mat);
                    _animBuf.Add(item.anim);
                    _blendBuf.Add(Vector4.zero);
                    _fxBuf.Add(item.fx);
                    _tintBuf.Add(item.tint);
                }

                _mpb.Clear();
                _mpb.SetVectorArray("_AnimParams", _animBuf);
                _mpb.SetVectorArray("_BlendParams", _blendBuf);
                _mpb.SetVectorArray("_FxParams", _fxBuf);
                _mpb.SetVectorArray("_TintColor", _tintBuf);

                var rp = new RenderParams(mat)
                {
                    matProps = _mpb,
                    shadowCastingMode = ShadowCastingMode.On,
                    receiveShadows = true
                };
                Graphics.RenderMeshInstanced(rp, mesh, 0, _matrixBuf);
            }
        }

        private static Vector4 EvaluateClip(DecodedVatModel model, string clipName, float timeSec)
        {
            if (model == null || model.Meta.Clips.Count == 0) return Vector4.zero;
            if (!model.Meta.Clips.TryGetValue(clipName, out var clip))
            {
                if (!model.Meta.Clips.TryGetValue("walk", out clip))
                {
                    foreach (var any in model.Meta.Clips.Values) { clip = any; break; }
                }
            }
            if (clip == null || clip.FrameCount <= 1) return new Vector4(clip?.StartFrame ?? 0, clip?.StartFrame ?? 0, 0f, 0f);

            float dur = Mathf.Max(0.05f, clip.Duration);
            float norm = clip.Loop ? Mathf.Repeat(timeSec, dur) / dur : Mathf.Clamp01(timeSec / dur);
            float fLocal = norm * (clip.FrameCount - 1);
            int fA = clip.StartFrame + Mathf.FloorToInt(fLocal);
            int fB = Mathf.Min(clip.StartFrame + clip.FrameCount - 1, fA + 1);
            float frac = fLocal - Mathf.Floor(fLocal);
            return new Vector4(fA, fB, frac, 0f);
        }

        private IEnumerator PreloadCoreModelsCoroutine()
        {
            string[] coreModels = { "soldier2", "vanguard", "wwzombie", "prisoner", "zombiegirl", "ch10", "mutant", "pumpkinhulk" };
            for (int i = 0; i < coreModels.Length; i++)
            {
                if (!_models.ContainsKey(coreModels[i]) && !_loadingModels.Contains(coreModels[i]))
                {
                    yield return LoadSingleModelCoroutine(coreModels[i]);
                }
            }
            IsReady = true;
        }

        private IEnumerator LoadSingleModelCoroutine(string modelName)
        {
            _loadingModels.Add(modelName);
            string baseDir = Path.Combine(Application.streamingAssetsPath, "Models");
            string jsonPath = Path.Combine(baseDir, modelName + ".json");
            byte[] jsonBytes = null;
            yield return ReadStreamingBytes(jsonPath, b => jsonBytes = b);
            if (jsonBytes == null)
            {
                _loadingModels.Remove(modelName);
                yield break;
            }

            string jsonText = System.Text.Encoding.UTF8.GetString(jsonBytes);
            VatModelMetadata meta = VatModelParser.ParseMetadata(jsonText);

            var binChunks = new List<byte[]>(meta.Chunks);
            int totalBytes = 0;
            for (int c = 0; c < meta.Chunks; c++)
            {
                string binPath = Path.Combine(baseDir, modelName + (c == 0 ? ".bin" : $".{c}.bin"));
                byte[] chunk = null;
                yield return ReadStreamingBytes(binPath, b => chunk = b);
                if (chunk == null)
                {
                    _loadingModels.Remove(modelName);
                    yield break;
                }
                binChunks.Add(chunk);
                totalBytes += chunk.Length;
            }

            byte[] merged = binChunks.Count == 1 ? binChunks[0] : new byte[totalBytes];
            if (binChunks.Count > 1)
            {
                int pos = 0;
                for (int c = 0; c < binChunks.Count; c++)
                {
                    Buffer.BlockCopy(binChunks[c], 0, merged, pos, binChunks[c].Length);
                    pos += binChunks[c].Length;
                }
            }

            DecodedVatModel decoded = VatModelParser.DecodeBinary(modelName, meta, merged, true);
            Texture2D albedo = null;
            Texture2D normal = null;
            if (!string.IsNullOrEmpty(meta.TextureFile))
            {
                byte[] texBytes = null;
                yield return ReadStreamingBytes(Path.Combine(baseDir, meta.TextureFile), b => texBytes = b);
                if (texBytes != null)
                {
                    albedo = new Texture2D(2, 2, TextureFormat.RGBA32, true, false);
                    albedo.LoadImage(texBytes);
                }
            }
            if (!string.IsNullOrEmpty(meta.NormalTextureFile))
            {
                byte[] nBytes = null;
                yield return ReadStreamingBytes(Path.Combine(baseDir, meta.NormalTextureFile), b => nBytes = b);
                if (nBytes != null)
                {
                    normal = new Texture2D(2, 2, TextureFormat.RGBA32, true, true);
                    normal.LoadImage(nBytes);
                }
            }

            _models[modelName] = CreateGpuVatAsset(decoded, albedo, normal);

            // Also load optional gibs json if present
            string gibPath = Path.Combine(baseDir, modelName + "-gibs.json");
            byte[] gibBytes = null;
            yield return ReadStreamingBytes(gibPath, b => gibBytes = b);
            if (gibBytes != null)
            {
                var gibs = VatModelParser.ParseGibs(System.Text.Encoding.UTF8.GetString(gibBytes));
                var meshes = new List<Mesh>(gibs.Count);
                foreach (var g in gibs)
                {
                    meshes.Add(BuildGibMesh(g));
                }
                _gibMeshes[modelName] = meshes;
            }
            _loadingModels.Remove(modelName);
        }

        private GpuVatAsset CreateGpuVatAsset(DecodedVatModel decoded, Texture2D albedo, Texture2D normalMap)
        {
            var meta = decoded.Meta;
            int vCount = meta.VertexCount;

            var mesh = new Mesh { name = decoded.Name };
            if (vCount > 60000) mesh.indexFormat = IndexFormat.UInt32;

            var verts = new Vector3[vCount];
            var norms = new Vector3[vCount];
            var cols = new Color[vCount];
            var uvs = new Vector2[vCount];
            var metaUv1 = new List<Vector4>(vCount);

            for (int i = 0; i < vCount; i++)
            {
                verts[i] = DeadTideApp.ToUnity(decoded.RestPositions[i]);
                norms[i] = DeadTideApp.ToUnity(decoded.RestNormals[i]);
                cols[i] = DeadTideApp.ToColor(decoded.VertexColors[i]);
                uvs[i] = new Vector2(decoded.Uvs[i * 2], 1f - decoded.Uvs[i * 2 + 1]);
                metaUv1.Add(new Vector4(decoded.PartIds[i], decoded.GroupIds[i], decoded.TintWeights[i], i));
            }

            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.colors = cols;
            mesh.uv = uvs;
            mesh.SetUVs(1, metaUv1);
            mesh.SetTriangles(decoded.Indices, 0);
            mesh.RecalculateTangents();
            mesh.bounds = new Bounds(new Vector3(0f, 1.2f, 0f), new Vector3(4f, 4f, 4f));

            int texH = meta.RowsPerFrame * meta.TotalFrames;
            var posTex = new Texture2D(meta.TextureWidth, texH, TextureFormat.RGBAHalf, false, true)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var normTex = new Texture2D(meta.TextureWidth, texH, TextureFormat.RGBA32, false, true)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            var posPixels = new Color[meta.TextureWidth * texH];
            var normPixels = new Color[meta.TextureWidth * texH];
            int texelsPerFrame = meta.TextureWidth * meta.RowsPerFrame;

            for (int f = 0; f < meta.TotalFrames; f++)
            {
                int srcBase = f * vCount;
                int dstBase = f * texelsPerFrame;
                for (int v = 0; v < vCount; v++)
                {
                    Vec3 p = decoded.FramePositions[srcBase + v];
                    Vec3 n = decoded.FrameNormals[srcBase + v];
                    posPixels[dstBase + v] = new Color(p.X, p.Y, p.Z, 1f);
                    normPixels[dstBase + v] = new Color(n.X * 0.5f + 0.5f, n.Y * 0.5f + 0.5f, n.Z * 0.5f + 0.5f, 1f);
                }
            }

            posTex.SetPixels(posPixels);
            posTex.Apply(false, true);
            normTex.SetPixels(normPixels);
            normTex.Apply(false, true);

            var mat = new Material(_crowdShader) { enableInstancing = true };
            mat.SetFloat("_HasVat", 1f);
            mat.SetVector("_VatDims", new Vector4(meta.TextureWidth, meta.RowsPerFrame, texH, 1f / meta.TextureWidth));
            mat.SetTexture("_VatPosTex", posTex);
            mat.SetTexture("_VatNormTex", normTex);
            mat.SetFloat("_HasBaseMap", albedo != null ? 1f : 0f);
            if (albedo != null) mat.SetTexture("_BaseMap", albedo);
            mat.SetFloat("_HasNormalMap", normalMap != null ? 1f : 0f);
            if (normalMap != null) mat.SetTexture("_BumpMap", normalMap);

            return new GpuVatAsset
            {
                Data = decoded,
                Mesh = mesh,
                Material = mat,
                PosTex = posTex,
                NormTex = normTex,
                AlbedoTex = albedo,
                NormalMapTex = normalMap,
                ModelScale = (decoded.Name == "soldier2" || decoded.Name == "vanguard") ? 1.3f :
                    (meta.Scale > 0.01f ? meta.Scale : 1.6f)
            };
        }

        private static Mesh BuildGibMesh(DecodedGibChunk gib)
        {
            int n = gib.Positions.Length;
            var mesh = new Mesh { name = $"Gib_{gib.GroupId}" };
            var verts = new Vector3[n];
            var cols = new Color[n];
            var tris = new int[n];
            Vector3 center = DeadTideApp.ToUnity(gib.Center);
            for (int i = 0; i < n; i++)
            {
                verts[i] = DeadTideApp.ToUnity(gib.Positions[i]) - center;
                cols[i] = DeadTideApp.ToColor(gib.Colors[i]);
                tris[i] = i;
            }
            mesh.vertices = verts;
            mesh.colors = cols;
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static IEnumerator ReadStreamingBytes(string path, Action<byte[]> onComplete)
        {
            if (path.Contains("://") || path.Contains(":///"))
            {
                using (var req = UnityWebRequest.Get(path))
                {
                    yield return req.SendWebRequest();
                    if (req.result == UnityWebRequest.Result.Success) onComplete?.Invoke(req.downloadHandler.data);
                    else onComplete?.Invoke(null);
                }
            }
            else if (File.Exists(path))
            {
                onComplete?.Invoke(File.ReadAllBytes(path));
            }
            else
            {
                onComplete?.Invoke(null);
            }
        }

        private void BuildMagmaTitanModel()
        {
            _magmaTitanRoot = new GameObject("MagmaTitanBoss");
            _magmaTitanRoot.transform.SetParent(transform, false);
            _magmaTitanMat = new Material(_moltenShader);
            _magmaVortexMat = new Material(_vortexShader);
            _magmaPoolMat = new Material(_vortexShader);
            _magmaPoolMat.SetFloat("_RadialMode", 1f);

            if (_catalog != null && _catalog.MagmaTitanPrefab != null)
            {
                GameObject model = Instantiate(_catalog.MagmaTitanPrefab, _magmaTitanRoot.transform, false);
                model.name = "SculptedMagmaTitan";
                Collider[] cols = model.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < cols.Length; i++) Destroy(cols[i]);
                MeshRenderer[] rends = model.GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < rends.Length; i++) rends[i].sharedMaterial = _magmaTitanMat;

                _magmaHead = FindChildRecursive(model.transform, "Head");
                _magmaJaw = FindChildRecursive(model.transform, "Jaw");
                _magmaTail = FindChildRecursive(model.transform, "Tail");
                Transform armL = FindChildRecursive(model.transform, "ArmL");
                Transform armR = FindChildRecursive(model.transform, "ArmR");
                Transform legL = FindChildRecursive(model.transform, "LegL");
                Transform legR = FindChildRecursive(model.transform, "LegR");
                if (armL != null && armR != null) _magmaArms = new[] { armL, armR };
                if (legL != null && legR != null) _magmaLegs = new[] { legL, legR };
            }
            else
            {
                CreateTitanPart("Torso", PrimitiveType.Capsule, new Vector3(0f, 1.0f, 0f), new Vector3(0.75f, 0.58f, 0.58f), new Color(0.2f, 0.1f, 0.1f));
                _magmaHead = CreateTitanPart("Head", PrimitiveType.Sphere, new Vector3(0f, 1.58f, 0.18f), new Vector3(0.42f, 0.38f, 0.52f), new Color(0.3f, 0.1f, 0.1f)).transform;
                for (int i = 0; i < 6; i++)
                {
                    float y = 1.68f - i * 0.19f;
                    float z = -0.25f - i * 0.05f;
                    var sp = CreateTitanPart($"Spine_{i}", PrimitiveType.Cube, new Vector3(0f, y, z), new Vector3(0.10f, 0.24f, 0.18f), Color.red);
                    sp.transform.localRotation = Quaternion.Euler(-28f, 0f, 0f);
                }
                Transform armL = CreateTitanPart("ArmL", PrimitiveType.Capsule, new Vector3(-0.55f, 1.05f, 0.1f), new Vector3(0.24f, 0.48f, 0.24f), new Color(0.5f, 0.1f, 0.1f)).transform;
                Transform armR = CreateTitanPart("ArmR", PrimitiveType.Capsule, new Vector3(0.55f, 1.05f, 0.1f), new Vector3(0.24f, 0.48f, 0.24f), new Color(0.5f, 0.1f, 0.1f)).transform;
                Transform legL = CreateTitanPart("LegL", PrimitiveType.Capsule, new Vector3(-0.26f, 0.35f, 0f), new Vector3(0.26f, 0.38f, 0.26f), new Color(0.2f, 0.1f, 0.1f)).transform;
                Transform legR = CreateTitanPart("LegR", PrimitiveType.Capsule, new Vector3(0.26f, 0.35f, 0f), new Vector3(0.26f, 0.38f, 0.26f), new Color(0.2f, 0.1f, 0.1f)).transform;
                _magmaArms = new[] { armL, armR };
                _magmaLegs = new[] { legL, legR };
            }

            // Blazing fiery eruption vortex cylinder & lava ring around Magma Titan's base
            _magmaVortexGo = new GameObject("MagmaSummonVortex");
            _magmaVortexGo.transform.SetParent(_magmaTitanRoot.transform, false);
            var mf = _magmaVortexGo.AddComponent<MeshFilter>();
            mf.sharedMesh = BuildOpenCylinderMesh(24, 0.92f, 1.35f);
            var mr = _magmaVortexGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _magmaVortexMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            var lavaFloor = GameObject.CreatePrimitive(PrimitiveType.Quad);
            lavaFloor.name = "MagmaLavaPool";
            lavaFloor.transform.SetParent(_magmaVortexGo.transform, false);
            lavaFloor.transform.localPosition = new Vector3(0f, 0.025f, 0f);
            lavaFloor.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            lavaFloor.transform.localScale = Vector3.one * 2.15f;
            Destroy(lavaFloor.GetComponent<Collider>());
            var fmr = lavaFloor.GetComponent<MeshRenderer>();
            fmr.sharedMaterial = _magmaPoolMat;
            fmr.shadowCastingMode = ShadowCastingMode.Off;

            var glowGo = new GameObject("MagmaPointGlow");
            glowGo.transform.SetParent(_magmaTitanRoot.transform, false);
            glowGo.transform.localPosition = new Vector3(0f, 1.1f, 0.35f);
            _magmaLight = glowGo.AddComponent<Light>();
            _magmaLight.type = LightType.Point;
            _magmaLight.color = new Color(1f, 0.44f, 0.12f);
            _magmaLight.range = 24f;
            _magmaLight.intensity = 18f;

            _magmaTitanRoot.SetActive(false);
        }

        private GameObject CreateTitanPart(string partName, PrimitiveType type, Vector3 pos, Vector3 scale, Color vertCol)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = partName;
            go.transform.SetParent(_magmaTitanRoot.transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            Destroy(go.GetComponent<Collider>());

            MeshFilter mf = go.GetComponent<MeshFilter>();
            Mesh m = Instantiate(mf.sharedMesh);
            var cols = new Color[m.vertexCount];
            for (int i = 0; i < cols.Length; i++) cols[i] = vertCol;
            m.colors = cols;
            mf.sharedMesh = m;

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _magmaTitanMat;
            return go;
        }

        private void UpdateMagmaTitanTransform(ZombieState boss, CombatSimulation sim, float time)
        {
            if (_magmaTitanRoot == null) return;
            float sc = boss.Scale * 1.25f;
            float stride = Mathf.Sin(boss.AnimPhase * 1.1f);
            float hopY = boss.IsHopping ? Mathf.Abs(stride) * 0.45f : 0f;

            _magmaTitanRoot.transform.position = new Vector3(boss.X, boss.Y + hopY, boss.Z);
            _magmaTitanRoot.transform.rotation = Quaternion.Euler(boss.IsDying ? Mathf.Min(85f, boss.DyingTimer * 65f) : 0f, 180f - boss.Yaw * Mathf.Rad2Deg, 0f);
            _magmaTitanRoot.transform.localScale = Vector3.one * sc;

            bool roaring = !boss.HasFinishedOpeningRoar || boss.Enraged;
            if (_magmaHead != null)
            {
                _magmaHead.localRotation = Quaternion.Euler(Mathf.Sin(time * 2.5f) * 5f, Mathf.Sin(time * 1.7f) * 9f, 0f);
            }
            if (_magmaJaw != null)
            {
                float jawOpen = roaring ? 28f + Mathf.Sin(time * 14f) * 6f : 10f + Mathf.Sin(time * 4.5f) * 5f;
                _magmaJaw.localRotation = Quaternion.Euler(jawOpen, 0f, 0f);
            }
            if (_magmaTail != null)
            {
                _magmaTail.localRotation = Quaternion.Euler(0f, Mathf.Sin(time * 3.2f) * 22f, 0f);
            }

            if (_magmaArms.Length == 2)
            {
                bool showL = !sim.Save.GoreEnabled || (boss.SeveredMask & BodyPartMask.LeftArm) == 0;
                bool showR = !sim.Save.GoreEnabled || (boss.SeveredMask & BodyPartMask.RightArm) == 0;
                _magmaArms[0].gameObject.SetActive(showL);
                _magmaArms[1].gameObject.SetActive(showR);
                float slam = boss.IsAttacking ? Mathf.Sin(time * 8f) * 38f : stride * 24f;
                _magmaArms[0].localRotation = Quaternion.Euler(slam, 0f, 16f);
                _magmaArms[1].localRotation = Quaternion.Euler(-slam, 0f, -16f);
            }
            if (_magmaLegs.Length == 2)
            {
                bool showLL = !sim.Save.GoreEnabled || (boss.SeveredMask & BodyPartMask.LeftLeg) == 0;
                bool showRL = !sim.Save.GoreEnabled || (boss.SeveredMask & BodyPartMask.RightLeg) == 0;
                _magmaLegs[0].gameObject.SetActive(showLL);
                _magmaLegs[1].gameObject.SetActive(showRL);
                _magmaLegs[0].localRotation = Quaternion.Euler(stride * 22f, 0f, 0f);
                _magmaLegs[1].localRotation = Quaternion.Euler(-stride * 22f, 0f, 0f);
            }

            bool flareVortex = !boss.IsDying && (sim.Phase == GamePhase.Menu || sim.Phase == GamePhase.BossIntro || boss.Enraged || boss.RoarTimer > 0f);
            float vortexPower = boss.IsDying ? 0.25f : (flareVortex ? 1.55f : 0.95f);
            if (_magmaVortexGo != null)
            {
                _magmaVortexGo.SetActive(!boss.IsDying || boss.DyingTimer < 1.2f);
                _magmaVortexGo.transform.localRotation = Quaternion.Euler(0f, time * 72f, 0f);
            }
            if (_magmaVortexMat != null)
            {
                _magmaVortexMat.SetFloat("_Intensity", vortexPower);
            }
            if (_magmaPoolMat != null)
            {
                _magmaPoolMat.SetFloat("_Intensity", vortexPower);
            }
            if (_magmaLight != null)
            {
                _magmaLight.intensity = (flareVortex ? 26f : 14f) * (0.85f + 0.15f * Mathf.Sin(time * 9f));
            }
            if (_magmaTitanMat != null)
            {
                _magmaTitanMat.SetFloat("_Enrage", boss.Enraged ? 1f : 0f);
                _magmaTitanMat.SetFloat("_HitFlash", Mathf.Clamp01(boss.FlashTimer * 12f));
                _magmaTitanMat.SetFloat("_FreezeAmount", sim.PowerRemaining(PowerUpId.Freeze) > 0f ? 1f : 0f);
            }
        }

        private static Transform FindChildRecursive(Transform root, string targetName)
        {
            if (root == null) return null;
            if (string.Equals(root.name, targetName, StringComparison.OrdinalIgnoreCase)) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform hit = FindChildRecursive(root.GetChild(i), targetName);
                if (hit != null) return hit;
            }
            return null;
        }

        private static Mesh BuildOpenCylinderMesh(int segs, float radius, float height)
        {
            var mesh = new Mesh { name = "MagmaVortexCylinder" };
            var verts = new Vector3[(segs + 1) * 2];
            var uvs = new Vector2[(segs + 1) * 2];
            var tris = new int[segs * 6];
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float a = u * Mathf.PI * 2f;
                float x = Mathf.Cos(a) * radius;
                float z = Mathf.Sin(a) * radius;
                verts[i * 2] = new Vector3(x, 0f, z);
                verts[i * 2 + 1] = new Vector3(x * 1.18f, height, z * 1.18f);
                uvs[i * 2] = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);
                if (i < segs)
                {
                    int b = i * 2;
                    int t = i * 6;
                    tris[t + 0] = b; tris[t + 1] = b + 1; tris[t + 2] = b + 3;
                    tris[t + 3] = b; tris[t + 4] = b + 3; tris[t + 5] = b + 2;
                }
            }
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            return mesh;
        }

        private static Mesh BuildFallbackCapsuleMesh()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Mesh m = Instantiate(go.GetComponent<MeshFilter>().sharedMesh);
            Destroy(go);
            var uv1 = new List<Vector4>(m.vertexCount);
            var cols = new Color[m.vertexCount];
            for (int i = 0; i < m.vertexCount; i++)
            {
                uv1.Add(new Vector4(0f, 0f, 1f, i));
                cols[i] = Color.white;
            }
            m.colors = cols;
            m.SetUVs(1, uv1);
            return m;
        }
    }
}
