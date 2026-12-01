using System;
using System.IO;
using System.Linq;
using Photon.Pun;
using Photon.Realtime;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class FellowshipBuild
{
    private const string ScenePath = "Assets/Scenes/AI Test Scene.unity";
    private const string PhotonSettingsPath = "Assets/Photon/PhotonUnityNetworking/Resources/PhotonServerSettings.asset";
    private const string PhotonRecoveryPath = "Library/CannibalCafeFellowship-PhotonServerSettings.backup";
    private const string DefaultBuildPath = "Builds/Fellowship/CannibalCafeFellowship.exe";
    private const string DefaultLocalTestBuildPath = "Builds/Fellowship-dev/CannibalCafeFellowship.exe";

    internal static bool IsLocalTest(string[] args) => Array.IndexOf(args, "-fellowshipLocalTest") >= 0;

    [MenuItem("Cannibal Café/Compiler la démo Fellowship Windows")]
    public static void BuildWindows()
    {
        const BuildTarget target = BuildTarget.StandaloneWindows64;
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target))
            throw new BuildFailedException("Installe le module Windows Build Support dans Unity Hub.");
        if (EditorUserBuildSettings.activeBuildTarget != target)
            throw new BuildFailedException("Active la plateforme Windows dans Unity ou lance l’éditeur avec -buildTarget Win64.");
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
            throw new BuildFailedException($"Scène Fellowship introuvable ({ScenePath}).");
        string[] args = Environment.GetCommandLineArgs();
        bool localTest = IsLocalTest(args);
        if (!localTest && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CANNIBALCAFE_RELAY_URL")))
            throw new BuildFailedException("Définis CANNIBALCAFE_RELAY_URL sur l’URL HTTPS du relais Fellowship.");

        string output = Path.GetFullPath(GetBuildPath(args, localTest));
        if (!output.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            throw new BuildFailedException("Le chemin du build Fellowship doit se terminer par .exe.");
        Directory.CreateDirectory(Path.GetDirectoryName(output));

        BuildReport report = BuildSoloPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = output,
            target = target,
            extraScriptingDefines = new[] { "CANNIBALCAFE_FELLOWSHIP" },
            // The scene embeds an environment value outside Unity's asset dependency graph.
            options = BuildOptions.CleanBuildCache | (localTest ? BuildOptions.Development : BuildOptions.None)
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException($"Échec du build Fellowship ({report.summary.result}).");

        string streamingAssets = Path.Combine(Path.ChangeExtension(output, null) + "_Data", "StreamingAssets");
        if (Directory.Exists(streamingAssets))
        {
            File.Delete(Path.Combine(streamingAssets, "google-services.json"));
            File.Delete(Path.Combine(streamingAssets, "google-services-desktop.json"));
        }

        Debug.Log($"Build Fellowship prêt. {output}");
    }

    private static BuildReport BuildSoloPlayer(BuildPlayerOptions options)
    {
        var settings = AssetDatabase.LoadAssetAtPath<ServerSettings>(PhotonSettingsPath);
        AppSettings original = settings != null ? settings.AppSettings : null;
        if (original == null)
            return BuildPipeline.BuildPlayer(options);

        var soloSettings = original.CopyTo(new AppSettings());
        soloSettings.AppIdRealtime = "";
        soloSettings.AppIdFusion = "";
        soloSettings.AppIdChat = "";
        soloSettings.AppIdVoice = "";

        byte[] sourceAsset = File.ReadAllBytes(PhotonSettingsPath);
        string unsavedSettings = EditorUtility.IsDirty(settings) ? EditorJsonUtility.ToJson(settings) : null;
        const ImportAssetOptions importOptions = ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport;

        if (File.Exists(PhotonRecoveryPath) && !File.ReadAllBytes(PhotonRecoveryPath).SequenceEqual(sourceAsset))
            throw new BuildFailedException($"Une compilation précédente a été interrompue. Vérifie la sauvegarde Photon {PhotonRecoveryPath} avant de compiler de nouveau.");

        File.WriteAllBytes(PhotonRecoveryPath, sourceAsset);
        try
        {
            // Player Resources use the imported asset, so an in-memory copy alone is insufficient.
            settings.AppSettings = soloSettings;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
            AssetDatabase.ImportAsset(PhotonSettingsPath, importOptions);
            return BuildPipeline.BuildPlayer(options);
        }
        finally
        {
            File.WriteAllBytes(PhotonSettingsPath, sourceAsset);
            AssetDatabase.ImportAsset(PhotonSettingsPath, importOptions);
            if (unsavedSettings != null)
            {
                var restoredSettings = AssetDatabase.LoadAssetAtPath<ServerSettings>(PhotonSettingsPath);
                EditorJsonUtility.FromJsonOverwrite(unsavedSettings, restoredSettings);
                EditorUtility.SetDirty(restoredSettings);
            }
            File.Delete(PhotonRecoveryPath);
        }
    }

    private static string GetBuildPath(string[] args, bool localTest)
    {
        int option = Array.IndexOf(args, "-fellowshipBuildPath");
        if (option < 0)
            return localTest ? DefaultLocalTestBuildPath : DefaultBuildPath;
        if (option + 1 == args.Length || string.IsNullOrWhiteSpace(args[option + 1]) || args[option + 1].StartsWith("-", StringComparison.Ordinal))
            throw new BuildFailedException("Donne un chemin après -fellowshipBuildPath.");
        return args[option + 1];
    }
}
