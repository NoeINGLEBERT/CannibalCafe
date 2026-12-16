using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CannibalCafe.SpeedEating
{
    public static class SpeedEatingBuild
    {
        [MenuItem("Cannibal Café/Vérifier Speed Eating")]
        public static void Check()
        {
            AccountFlowChecks.Run();
            CharacterChecks.Run();
            DinnerRulesChecks.Run();
            Debug.Log("Speed Eating checks passed.");
        }

        [MenuItem("Cannibal Café/Compiler Speed Eating Windows")]
        public static void Windows() => Build(false);

        // Separate test player with a simulated guest and clock. No credentials or relay required.
        public static void TestPlayer() => Build(true);

        private static void Build(bool check)
        {
            Check();
            string folder = check ? "SpeedEating-Check" : "SpeedEating";
            string output = Path.GetFullPath($"Builds/{folder}/CannibalCafe.exe");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/MainLobby.unity" },
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                extraScriptingDefines = check ? new[] { "CANNIBALCAFE_TEST_PLAYER" } : Array.Empty<string>(),
                // Scene filtering and the configurable relay address are build-time inputs.
                options = BuildOptions.CleanBuildCache | (check ? BuildOptions.Development : BuildOptions.None)
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"Build Speed Eating: {report.summary.result}");

            // The Windows player uses PlayFab and Photon. Leave mobile Firebase files out.
            string streaming = Path.Combine(Path.ChangeExtension(output, null) + "_Data", "StreamingAssets");
            if (!Directory.Exists(streaming)) return;
            File.Delete(Path.Combine(streaming, "google-services.json"));
            File.Delete(Path.Combine(streaming, "google-services-desktop.json"));
        }
    }

    public sealed class DinnerSceneFilter : IProcessSceneWithReport
    {
        public int callbackOrder => 0;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null || scene.path != "Assets/Scenes/MainLobby.unity") return;
            // The unused prototype form has serialized sample credentials. Exclude it from
            // the build copy on every platform, leaving the designer's scene untouched.
            foreach (var root in scene.GetRootGameObjects())
            {
                if (!root.TryGetComponent<CafeLobby>(out _)) continue;
                var legacy = root.transform.Find("LoginPanel (Unused)");
                if (legacy) UnityEngine.Object.DestroyImmediate(legacy.gameObject);
            }
        }
    }
}
