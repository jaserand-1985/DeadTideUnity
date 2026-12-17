using System;
using System.Collections.Generic;
using System.IO;
using DeadTide.Unity;
using UnityEditor;
using UnityEditor.Build;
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

        public static string[] ShaderNames()
        {
            return new[]
            {
                CrowdRenderer.CrowdShaderName,
                CrowdRenderer.MoltenShaderName,
                WorldBuilder.RoadShaderName,
                WorldBuilder.SkyShaderName,
                GateAndCrateView.HoloGateShaderName,
                CombatVfxAndPhysics.FireSmokeShaderName,
                CombatVfxAndPhysics.DecalShaderName
            };
        }

        [MenuItem("Dead Tide/Set up Project & Build")]
        public static void SetUpProject()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("Dead Tide Setup: stop Play mode before running setup.");
                return;
            }

            EnsureFolders();
            CreateOrUpdateUrpAssets();
            VolumeProfile volumeProfile = CreateOrUpdatePostProfile();
            CreateGameSceneIfMissing(volumeProfile);
            PutGameSceneFirstInBuildSettings();
            bool shadersOk = IncludeShaders();
            ConfigurePlatformSettings();
            AssetDatabase.SaveAssets();

            Debug.Log("Dead Tide Setup: complete" + (shadersOk ? "." : " (warning: missing shader, see Console).") +
                      $" Open {GameScenePath} and press Play.");
        }

        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Settings")) AssetDatabase.CreateFolder("Assets", "Settings");
            if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");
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
            urpAsset.shadowDistance = isMobile ? 95f : 180f;
            urpAsset.supportsCameraDepthTexture = true;
            urpAsset.supportsCameraOpaqueTexture = true;

            var urpSo = new SerializedObject(urpAsset);
            SerializedProperty shadowResProp = urpSo.FindProperty("m_MainLightShadowmapResolution");
            if (shadowResProp != null) shadowResProp.intValue = isMobile ? 2048 : 4096;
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
            bloom.threshold.value = 1.05f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.55f;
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

        private static void CreateGameSceneIfMissing(VolumeProfile postProfile)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(GameScenePath) != null) return;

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
            sun.intensity = 2.8f;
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
            PlayerSettings.companyName = "DeadTide";
            PlayerSettings.productName = "Dead Tide";
            PlayerSettings.colorSpace = ColorSpace.Linear;

            // Android configuration: Vulkan + OpenGLES3 fallback, IL2CPP ARM64, API 26+
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.deadtide.unity");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 });

            // Windows PC configuration: D3D12 + Vulkan
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D12, GraphicsDeviceType.Vulkan, GraphicsDeviceType.Direct3D11 });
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
