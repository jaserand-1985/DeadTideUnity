using System;
using System.Collections.Generic;
using System.IO;
using DeadTide.Unity;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace DeadTide.Editor
{
    public static class DeadTideBuildSetup
    {
        public const string GameScenePath = "Assets/Scenes/DeadTide.unity";
        public const string SettingsFolder = "Assets/Settings";
        public const string PcUrpAssetPath = "Assets/Settings/URP_PC_Ultra.asset";
        public const string AndroidUrpAssetPath = "Assets/Settings/URP_Android_High.asset";
        public const string PostVolumeProfilePath = "Assets/Settings/DeadTide_PostProfile.asset";
        public const string AssetCatalogPath = "Assets/Resources/DeadTideAssetCatalog.asset";

        public static string[] ShaderNames()
        {
            return new[]
            {
                CrowdRenderer.CrowdShaderName,
                CrowdRenderer.MoltenShaderName,
                CrowdRenderer.MagmaVortexShaderName,
                WorldBuilder.RoadShaderName,
                WorldBuilder.SkyShaderName,
                WorldBuilder.SkyscraperShaderName,
                WorldBuilder.OceanShaderName,
                GateAndCrateView.HoloGateShaderName,
                CombatVfxAndPhysics.FireSmokeShaderName,
                CombatVfxAndPhysics.DecalShaderName
            };
        }

        [MenuItem("Dead Tide/Set up Project & Build")]
        public static void SetUpProject()
        {
            RunSetup(overwriteScene: false);
        }

        [MenuItem("Dead Tide/Rebuild Asset Catalog & Scene")]
        public static void RebuildCatalogAndScene()
        {
            RunSetup(overwriteScene: true);
        }

        [MenuItem("Dead Tide/Build Windows x64 Player")]
        public static void BuildWindowsPlayer()
        {
            BuildPlayerForTarget(BuildTarget.StandaloneWindows64, "Builds/Windows/DeadTide.exe");
        }

        [MenuItem("Dead Tide/Build Android APK (ARM64 Vulkan)")]
        public static void BuildAndroidApk()
        {
            BuildPlayerForTarget(BuildTarget.Android, "Builds/Android/DeadTide.apk");
        }

        private static void BuildPlayerForTarget(BuildTarget target, string outputPath)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("Dead Tide Build: stop Play mode before building.");
                return;
            }
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(GameScenePath) == null ||
                AssetDatabase.LoadAssetAtPath<DeadTideAssetCatalog>(AssetCatalogPath) == null)
            {
                RunSetup(overwriteScene: false);
            }

            string dir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            var scenes = new List<string>();
            foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
            {
                if (s.enabled && !string.IsNullOrEmpty(s.path)) scenes.Add(s.path);
            }
            if (scenes.Count == 0) scenes.Add(GameScenePath);

            var opts = new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = outputPath,
                target = target,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(opts);
            if (report.summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"Dead Tide Build ({target}): succeeded -> {outputPath} ({report.summary.totalSize / (1024 * 1024)} MB)");
            }
            else
            {
                Debug.LogError($"Dead Tide Build ({target}): {report.summary.result} ({report.summary.totalErrors} errors)");
            }
        }

        private static void RunSetup(bool overwriteScene)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("Dead Tide Setup: stop Play mode before running setup.");
                return;
            }

            EnsureFolders();
            ConfigureGroundTextureImporters();
            CreateOrUpdateAssetCatalog();
            CreateOrUpdateUrpAssets();
            VolumeProfile volumeProfile = CreateOrUpdatePostProfile();
            CreateGameScene(volumeProfile, overwriteScene);
            PutGameSceneFirstInBuildSettings();
            bool shadersOk = IncludeShaders();
            ConfigurePlatformSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("Dead Tide Setup: complete" + (shadersOk ? "." : " (warning: missing shader, see Console).") +
                      $" Open {GameScenePath} and press Play.");
        }

        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Settings")) AssetDatabase.CreateFolder("Assets", "Settings");
            if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        }

        private static void ConfigureGroundTextureImporters()
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources/Textures/Ground" });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;
                bool linearData = path.EndsWith("-n.png", StringComparison.OrdinalIgnoreCase) ||
                                  path.EndsWith("-orm.png", StringComparison.OrdinalIgnoreCase);
                bool dirty = false;
                if (ti.wrapMode != TextureWrapMode.Repeat) { ti.wrapMode = TextureWrapMode.Repeat; dirty = true; }
                if (ti.anisoLevel < 8) { ti.anisoLevel = 8; dirty = true; }
                if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; dirty = true; }
                if (ti.sRGBTexture != !linearData) { ti.sRGBTexture = !linearData; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
        }

        public static DeadTideAssetCatalog CreateOrUpdateAssetCatalog()
        {
            EnsureFolders();
            var catalog = AssetDatabase.LoadAssetAtPath<DeadTideAssetCatalog>(AssetCatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<DeadTideAssetCatalog>();
                AssetDatabase.CreateAsset(catalog, AssetCatalogPath);
            }

            // 27 Migrated Scenery GLBs
            catalog.BuildingMedium = LoadGlb("Assets/Art/Scenery/Building_Medium_2_001.glb");
            catalog.BuildingSmall = LoadGlb("Assets/Art/Scenery/Building_Small_1.glb");
            catalog.FactoryComplex = LoadGlb("Assets/Art/Scenery/factory.glb");
            catalog.FactoryHall = LoadGlb("Assets/Art/Scenery/factory_hall.glb");
            catalog.ContainerBlue = LoadGlb("Assets/Art/Scenery/container_blue.glb");
            catalog.ContainerOrange = LoadGlb("Assets/Art/Scenery/container_orange.glb");
            catalog.ContainerGrey = LoadGlb("Assets/Art/Scenery/container_grey.glb");

            catalog.Pine1 = LoadGlb("Assets/Art/Scenery/Pine_1.glb");
            catalog.Pine2 = LoadGlb("Assets/Art/Scenery/Pine_2.glb");
            catalog.CommonTree1 = LoadGlb("Assets/Art/Scenery/CommonTree_1.glb");
            catalog.CommonTree2 = LoadGlb("Assets/Art/Scenery/CommonTree_2.glb");
            catalog.Birch1 = LoadGlb("Assets/Art/Scenery/Birch_1.glb");
            catalog.DeadTree1 = LoadGlb("Assets/Art/Scenery/DeadTree_1.glb");
            catalog.DeadTree2 = LoadGlb("Assets/Art/Scenery/DeadTree_2.glb");
            catalog.TwistedTree1 = LoadGlb("Assets/Art/Scenery/TwistedTree_1.glb");
            catalog.BushCommon = LoadGlb("Assets/Art/Scenery/Bush_Common.glb");
            catalog.BushLarge = LoadGlb("Assets/Art/Scenery/Bush_Large.glb");
            catalog.Fern1 = LoadGlb("Assets/Art/Scenery/Fern_1.glb");
            catalog.GrassTall = LoadGlb("Assets/Art/Scenery/Grass_Common_Tall.glb");
            catalog.RockBig = LoadGlb("Assets/Art/Scenery/Rock_Big_1.glb");
            catalog.RockMedium1 = LoadGlb("Assets/Art/Scenery/Rock_Medium_1.glb");
            catalog.RockMedium2 = LoadGlb("Assets/Art/Scenery/Rock_Medium_2.glb");

            catalog.Streetlight = LoadGlb("Assets/Art/Scenery/Streetlight_Single.glb");
            catalog.TrafficLight = LoadGlb("Assets/Art/Scenery/TrafficLight.glb");
            catalog.Bollard = LoadGlb("Assets/Art/Scenery/Prop_Bollard.glb");
            catalog.Planter = LoadGlb("Assets/Art/Scenery/Prop_Planter_Single.glb");
            catalog.StopSign = LoadGlb("Assets/Art/Scenery/Sign_Stop.glb");

            // 16 Sculpted 3D Boss, Architecture & Gameplay Props
            catalog.MagmaTitanPrefab = LoadGlb("Assets/Art/Bosses/MagmaTitan.glb");
            catalog.ExplosiveBarrel = LoadGlb("Assets/Art/Props/ExplosiveBarrel.glb");
            catalog.SupplyCrate = LoadGlb("Assets/Art/Props/SupplyCrate.glb");
            catalog.MegaCache = LoadGlb("Assets/Art/Props/MegaCache.glb");
            catalog.BridgeTower = LoadGlb("Assets/Art/Props/BridgeTower.glb");
            catalog.BridgeTrussSegment = LoadGlb("Assets/Art/Props/BridgeTrussSegment.glb");
            catalog.JerseyBarrier = LoadGlb("Assets/Art/Props/JerseyBarrier.glb");
            catalog.WreckedCar = LoadGlb("Assets/Art/Props/WreckedCar.glb");
            catalog.Gravestone = LoadGlb("Assets/Art/Props/Gravestone.glb");
            catalog.IronFence = LoadGlb("Assets/Art/Props/IronFence.glb");
            catalog.SandstoneMesa = LoadGlb("Assets/Art/Props/SandstoneMesa.glb");
            catalog.WeaponRifle = LoadGlb("Assets/Art/Props/Weapon_Rifle.glb");
            catalog.WeaponMinigun = LoadGlb("Assets/Art/Props/Weapon_Minigun.glb");
            catalog.WeaponRocket = LoadGlb("Assets/Art/Props/Weapon_Rocket.glb");
            catalog.WeaponShotgun = LoadGlb("Assets/Art/Props/Weapon_Shotgun.glb");
            catalog.WeaponFlamer = LoadGlb("Assets/Art/Props/Weapon_Flamer.glb");

            EditorUtility.SetDirty(catalog);
            return catalog;
        }

        private static GameObject LoadGlb(string path)
        {
            GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (go == null)
            {
                Debug.LogWarning($"Dead Tide Setup: asset prefab not yet imported at '{path}'. Ensure glTFast finished importing.");
            }
            return go;
        }

        private static void CreateOrUpdateUrpAssets()
        {
            CreateUrpTierAsset(PcUrpAssetPath, "Assets/Settings/URP_PC_Renderer.asset", isMobile: false);
            UniversalRenderPipelineAsset pcAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PcUrpAssetPath);

            CreateUrpTierAsset(AndroidUrpAssetPath, "Assets/Settings/URP_Android_Renderer.asset", isMobile: true);
            UniversalRenderPipelineAsset androidAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AndroidUrpAssetPath);

            if (pcAsset != null)
            {
                GraphicsSettings.defaultRenderPipeline = pcAsset;
                QualitySettings.renderPipeline = pcAsset;
            }

            if (androidAsset != null)
            {
                int count = QualitySettings.count;
                for (int i = 0; i < count; i++)
                {
                    QualitySettings.SetQualityLevel(i, false);
                    string qName = QualitySettings.names[i];
                    bool mobile = qName.IndexOf("Low", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                  qName.IndexOf("Medium", StringComparison.OrdinalIgnoreCase) >= 0;
                    QualitySettings.renderPipeline = mobile ? androidAsset : pcAsset;
                }
            }
        }

        private static void CreateUrpTierAsset(string assetPath, string rendererPath, bool isMobile)
        {
            UniversalRendererData rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rendererData, rendererPath);
            }

            var rendererSo = new SerializedObject(rendererData);
            SerializedProperty modeProp = rendererSo.FindProperty("m_RenderingMode");
            if (modeProp != null) modeProp.intValue = (int)RenderingMode.ForwardPlus;
            SerializedProperty tileProp = rendererSo.FindProperty("m_UseTileOnlyMode");
            if (tileProp != null) tileProp.boolValue = isMobile;
            rendererSo.ApplyModifiedPropertiesWithoutUndo();
            TrySetBoolProperty(rendererData, "useTileOnlyMode", isMobile);
            EditorUtility.SetDirty(rendererData);

            UniversalRenderPipelineAsset urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath);
            if (urpAsset == null)
            {
                urpAsset = UniversalRenderPipelineAsset.Create(rendererData);
                AssetDatabase.CreateAsset(urpAsset, assetPath);
            }

            urpAsset.supportsHDR = true;
            urpAsset.msaaSampleCount = isMobile ? 2 : 4;
            urpAsset.renderScale = 1.0f;
            urpAsset.shadowCascadeCount = isMobile ? 2 : 4;
            urpAsset.shadowDistance = isMobile ? 105f : 195f;
            urpAsset.supportsCameraDepthTexture = true;
            urpAsset.supportsCameraOpaqueTexture = true;

            var urpSo = new SerializedObject(urpAsset);
            SerializedProperty shadowResProp = urpSo.FindProperty("m_MainLightShadowmapResolution");
            if (shadowResProp != null) shadowResProp.intValue = isMobile ? 2048 : 4096;
            SerializedProperty addModeProp = urpSo.FindProperty("m_AdditionalLightsRenderingMode");
            if (addModeProp != null) addModeProp.intValue = 1;
            SerializedProperty addLimitProp = urpSo.FindProperty("m_AdditionalLightsPerObjectLimit");
            if (addLimitProp != null) addLimitProp.intValue = 8;
            urpSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urpAsset);
        }

        private static VolumeProfile CreateOrUpdatePostProfile()
        {
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostVolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, PostVolumeProfilePath);
            }

            if (!profile.TryGet(out Tonemapping tone)) tone = profile.Add<Tonemapping>(true);
            tone.mode.overrideState = true;
            tone.mode.value = Enum.TryParse("AgX", out TonemappingMode agxMode) ? agxMode : TonemappingMode.ACES;

            if (!profile.TryGet(out Bloom bloom)) bloom = profile.Add<Bloom>(true);
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 0.95f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.62f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.68f;

            if (!profile.TryGet(out Vignette vig)) vig = profile.Add<Vignette>(true);
            vig.intensity.overrideState = true;
            vig.intensity.value = 0.22f;

            if (!profile.TryGet(out ChromaticAberration ca)) ca = profile.Add<ChromaticAberration>(true);
            ca.intensity.overrideState = true;
            ca.intensity.value = 0.06f;

            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static void CreateGameScene(VolumeProfile postProfile, bool overwrite)
        {
            bool exists = AssetDatabase.LoadAssetAtPath<SceneAsset>(GameScenePath) != null;
            if (exists && !overwrite) return;

            Scene before = SceneManager.GetActiveScene();
            Scene game = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(game);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 58f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 2600f;
            camGo.AddComponent<AudioListener>();
            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            urpCam.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            var sunGo = new GameObject("Sun");
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.intensity = 3.2f;
            RenderSettings.sun = sun;

            var volGo = new GameObject("GlobalPostVolume");
            Volume vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = postProfile;

            var appGo = new GameObject("DeadTideApp");
            DeadTideApp app = appGo.AddComponent<DeadTideApp>();
            app.ViewCamera = cam;
            app.SunLight = sun;

            EditorSceneManager.SaveScene(game, GameScenePath);
            if (before.IsValid() && before.isLoaded) SceneManager.SetActiveScene(before);
            EditorSceneManager.CloseScene(game, true);
        }

        private static void PutGameSceneFirstInBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(GameScenePath, true) };
            foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
            {
                if (s.path == GameScenePath) continue;
                scenes.Add(new EditorBuildSettingsScene(s.path, false));
            }
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        public static bool IncludeShaders()
        {
            var settings = new SerializedObject(GraphicsSettings.GetGraphicsSettings());
            SerializedProperty list = settings.FindProperty("m_AlwaysIncludedShaders");
            bool allFound = true;
            bool changed = false;

            foreach (string shaderName in ShaderNames())
            {
                Shader shader = Shader.Find(shaderName);
                if (shader == null)
                {
                    Debug.LogError($"Dead Tide Setup: shader '{shaderName}' could not be found.");
                    allFound = false;
                    continue;
                }
                if (ContainsShader(list, shader)) continue;
                int idx = list.arraySize;
                list.InsertArrayElementAtIndex(idx);
                list.GetArrayElementAtIndex(idx).objectReferenceValue = shader;
                changed = true;
            }

            if (changed)
            {
                settings.ApplyModifiedProperties();
                AssetDatabase.SaveAssetIfDirty(GraphicsSettings.GetGraphicsSettings());
            }
            return allFound;
        }

        public static bool AreAllShadersIncluded()
        {
            var settings = new SerializedObject(GraphicsSettings.GetGraphicsSettings());
            SerializedProperty list = settings.FindProperty("m_AlwaysIncludedShaders");
            foreach (string shaderName in ShaderNames())
            {
                Shader shader = Shader.Find(shaderName);
                if (shader == null || !ContainsShader(list, shader)) return false;
            }
            return true;
        }

        private static bool ContainsShader(SerializedProperty list, Shader shader)
        {
            for (int i = 0; i < list.arraySize; i++)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == shader) return true;
            }
            return false;
        }

        private static void ConfigurePlatformSettings()
        {
            ConfigureInputSystem();
            PlayerSettings.companyName = "DeadTide";
            PlayerSettings.productName = "Dead Tide";
            PlayerSettings.colorSpace = ColorSpace.Linear;

            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.deadtide.unity");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 });

            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D12, GraphicsDeviceType.Vulkan, GraphicsDeviceType.Direct3D11 });
        }

        private static void ConfigureInputSystem()
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            SerializedProperty prop = so.FindProperty("activeInputHandler");
            if (prop != null && prop.intValue != 2)
            {
                prop.intValue = 2;
                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
            }
        }

        private static void TrySetBoolProperty(object target, string propName, bool value)
        {
            var prop = target.GetType().GetProperty(propName);
            if (prop != null && prop.CanWrite && prop.PropertyType == typeof(bool))
            {
                prop.SetValue(target, value);
            }
        }
    }
}
