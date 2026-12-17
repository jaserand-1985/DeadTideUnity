using DeadTide.Unity;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DeadTide.Editor
{
    public sealed class DeadTideBuildCheck : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (AssetDatabase.LoadAssetAtPath<DeadTideAssetCatalog>(DeadTideBuildSetup.AssetCatalogPath) == null)
            {
                DeadTideBuildSetup.CreateOrUpdateAssetCatalog();
                AssetDatabase.SaveAssets();
            }

            if (!DeadTideBuildSetup.AreAllShadersIncluded())
            {
                throw new BuildFailedException(
                    "Dead Tide: custom shaders are not registered in Always Included Shaders. " +
                    "Run Dead Tide > Set up Project & Build before building.");
            }

            bool hasMainScene = false;
            foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
            {
                if (s.enabled && s.path == DeadTideBuildSetup.GameScenePath)
                {
                    hasMainScene = true;
                    break;
                }
            }

            if (!hasMainScene)
            {
                Debug.LogWarning(
                    $"Dead Tide: {DeadTideBuildSetup.GameScenePath} is not enabled in Build Settings. " +
                    "Run Dead Tide > Set up Project & Build.");
            }
        }
    }
}
