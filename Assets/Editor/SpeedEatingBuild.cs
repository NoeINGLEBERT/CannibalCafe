using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_ANDROID
using UnityEditor.Android;
#endif

namespace CannibalCafe.SpeedEating
{
    public static class SpeedEatingBuild
    {
        // Keep the café artwork and portrait defaults local to MainLobby. The same
        // Unity project also produces the independent, landscape Fellowship demo.
        sealed class MainLobbySettings : IDisposable
        {
            readonly bool splash = PlayerSettings.SplashScreen.show;
            readonly Color splashColor = PlayerSettings.SplashScreen.backgroundColor;
            readonly string version = PlayerSettings.bundleVersion;
            readonly FullScreenMode mode = PlayerSettings.fullScreenMode;
            readonly int width = PlayerSettings.defaultScreenWidth, height = PlayerSettings.defaultScreenHeight;
            readonly bool resizable = PlayerSettings.resizableWindow;
            readonly Texture2D[] icons = PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any);
#if UNITY_ANDROID
            readonly int versionCode = PlayerSettings.Android.bundleVersionCode;
            readonly PlatformIcon[] adaptive = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, AndroidPlatformIconKind.Adaptive);
#endif
            public void Apply(bool mobile)
            {
                PlayerSettings.SplashScreen.show = false;
                PlayerSettings.SplashScreen.backgroundColor = Color.black;
                if (version == "0.1" || version == "0.1.1" || version == "0.1.2")
                    PlayerSettings.bundleVersion = "0.1.3";
                var art = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Sprites/CannibalCafeIcon.png");
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { art }, IconKind.Any);
                if (!mobile)
                {
                    PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
                    PlayerSettings.defaultScreenWidth = 480;
                    PlayerSettings.defaultScreenHeight = 980;
                    PlayerSettings.resizableWindow = true;
                }
#if UNITY_ANDROID
                if (mobile)
                {
                    if (versionCode < 4) PlayerSettings.Android.bundleVersionCode = 4;
                    const string root = "Assets/Sprites/App Icon/CannibalCafeIcon";
                    var front = AssetDatabase.LoadAssetAtPath<Texture2D>(root + "Foreground.png");
                    var back = AssetDatabase.LoadAssetAtPath<Texture2D>(root + "Background.png");
                    var slots = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, AndroidPlatformIconKind.Adaptive);
                    foreach (var slot in slots) slot.SetTextures(new[] { back, front });
                    PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, AndroidPlatformIconKind.Adaptive, slots);
                }
#endif
            }

            public void Dispose()
            {
                PlayerSettings.SplashScreen.show = splash;
                PlayerSettings.SplashScreen.backgroundColor = splashColor;
                PlayerSettings.bundleVersion = version;
                PlayerSettings.fullScreenMode = mode;
                PlayerSettings.defaultScreenWidth = width;
                PlayerSettings.defaultScreenHeight = height;
                PlayerSettings.resizableWindow = resizable;
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown, icons, IconKind.Any);
#if UNITY_ANDROID
                PlayerSettings.Android.bundleVersionCode = versionCode;
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, AndroidPlatformIconKind.Adaptive, adaptive);
#endif
            }
        }

        [MenuItem("Cannibal Café/Vérifier Speed Eating")]
        public static void Check()
        {
            AccountFlowChecks.Run();
            CharacterChecks.Run();
            DinnerRulesChecks.Run();
            var pour = Resources.Load<AudioClip>("Cafe/Pour");
            if (!pour || pour.channels != 2 || pour.frequency != 44100 || Mathf.Abs(pour.length - 2.4f) > .005f)
                throw new BuildFailedException("Expected the complete stereo glass pour.");
            var music = Resources.Load<AudioClip>("CafeScore");
            if (!music || music.channels != 2 || music.frequency != 48000 || Mathf.Abs(music.length - 136.17023f) > .005f)
                throw new BuildFailedException("Expected the complete stereo master for the café loop.");
            Debug.Log($"Café music: {music.samples} stereo frames at {music.frequency} Hz, {music.loadType}.");
            Debug.Log("Speed Eating checks passed.");
        }

        [MenuItem("Cannibal Café/Compiler Speed Eating Windows")]
        public static void Windows() => Build(false);

        // Separate test player with a simulated guest and clock. No credentials or relay required.
        public static void TestPlayer() => Build(true);

        [MenuItem("Cannibal Café/Compiler Speed Eating Android (APK)")]
        public static void Android() => Apk(false);

        public static void AndroidTest() => Apk(true);

        private static void Apk(bool test)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
                throw new BuildFailedException("Installe Android Build Support, le SDK, le NDK et OpenJDK dans Unity Hub.");
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                throw new BuildFailedException("Active le profil Android avant de compiler l’APK.");
            if (PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) != ScriptingImplementation.IL2CPP ||
                (PlayerSettings.Android.targetArchitectures & AndroidArchitecture.ARM64) == 0)
                throw new BuildFailedException("La version Android requiert IL2CPP et ARM64.");
            Check();
            string path = Path.GetFullPath(test ? "Builds/Android-QA/CafeProbe.apk" : "Builds/Android/CannibalCafe.apk");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            bool bundle = EditorUserBuildSettings.buildAppBundle;
            bool export = EditorUserBuildSettings.exportAsGoogleAndroidProject;
            var rotation = PlayerSettings.defaultInterfaceOrientation;
            using var defaults = new MainLobbySettings();
            defaults.Apply(true);
            try
            {
                EditorUserBuildSettings.buildAppBundle = false;
                EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
                PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { "Assets/Scenes/MainLobby.unity" },
                    locationPathName = path,
                    target = BuildTarget.Android,
                    extraScriptingDefines = test ? new[] { "CANNIBALCAFE_TEST_PLAYER" } : Array.Empty<string>(),
                    // The scene processor embeds a different URL in a test APK.
                    // Unity can otherwise reuse MainLobby across the two builds.
                    options = BuildOptions.CleanBuildCache | (test ? BuildOptions.Development : BuildOptions.None)
                });
                if (report.summary.result != BuildResult.Succeeded || !File.Exists(path))
                    throw new BuildFailedException($"Build Android: {report.summary.result}");
                if (!test) VerifyReleaseRelay(path, true);
                Debug.Log($"Speed Eating APK built: {path} ({new FileInfo(path).Length} bytes)");
            }
            finally
            {
                EditorUserBuildSettings.buildAppBundle = bundle;
                EditorUserBuildSettings.exportAsGoogleAndroidProject = export;
                PlayerSettings.defaultInterfaceOrientation = rotation;
            }
        }

        // Check the scene actually shipped, including when a cached scene
        // bypassed OnProcessScene. The endpoint isn't stored in the assembly.
        static void VerifyReleaseRelay(string output, bool android)
        {
            string value = CannibalCafeRelayBuildSettings.MainLobbyReleaseRelay();
            if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
                throw new BuildFailedException("Adresse HTTPS de Mater-IA invalide.");
            using var scene = new MemoryStream();
            if (android)
            {
                using var apk = ZipFile.OpenRead(output);
                const string path = "assets/bin/Data/level0";
                var entry = apk.GetEntry(path);
                if (entry != null)
                {
                    using var file = entry.Open();
                    file.CopyTo(scene);
                }
                else
                {
                    for (int i = 0; (entry = apk.GetEntry(path + ".split" + i)) != null; i++)
                    {
                        using var part = entry.Open();
                        part.CopyTo(scene);
                    }
                }
            }
            else
            {
                using var file = File.OpenRead(Path.Combine(Path.ChangeExtension(output, null) + "_Data", "level0"));
                file.CopyTo(scene);
            }

            var url = Encoding.UTF8.GetBytes(uri.AbsoluteUri.TrimEnd('/'));
            var field = new byte[sizeof(int) + url.Length];
            BitConverter.GetBytes(url.Length).CopyTo(field, 0);
            url.CopyTo(field, sizeof(int));
            if (scene.GetBuffer().AsSpan(0, (int)scene.Length).IndexOf(field) < 0)
                throw new BuildFailedException("Adresse HTTPS de Mater-IA absente de la scène MainLobby compilée.");
            Debug.Log("Speed Eating release relay verified in MainLobby.");
        }

        private static void Build(bool check)
        {
            Check();
            using var defaults = new MainLobbySettings();
            defaults.Apply(false);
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
            if (!check) VerifyReleaseRelay(output, false);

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
