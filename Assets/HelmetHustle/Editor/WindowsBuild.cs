using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine.Rendering;

namespace HelmetHustle.Editor
{
    public static class WindowsBuild
    {
        public const string ScenePath = "Assets/HelmetHustle/Scenes/CampusLevel1.unity";

        [MenuItem("Helmet Hustle/Build Windows MVP")]
        public static void BuildWindows()
        {
            if (EditorApplication.isCompiling || BuildPipeline.isBuildingPlayer) throw new InvalidOperationException("Wait for current compilation/build to finish.");
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
            Directory.CreateDirectory("Builds/Windows");
            // Pipeline's preprocessor also reads this flag for custom scripted builds.
            var previousDevelopment = EditorUserBuildSettings.development;
            BuildReport report;
            try
            {
                EditorUserBuildSettings.development = true;
                report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = "Builds/Windows/HelmetHustle.exe", target = BuildTarget.StandaloneWindows64, options = BuildOptions.Development });
            }
            finally { EditorUserBuildSettings.development = previousDevelopment; }
            Directory.CreateDirectory("Docs/MVP");
            File.WriteAllText("Docs/MVP/build-result.txt", report.summary.result + "\nErrors: " + report.summary.totalErrors + "\nWarnings: " + report.summary.totalWarnings);
            if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Windows build failed. See build-result.txt and Editor log.");
        }
    }
}
