using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine.SceneManagement;

public sealed class CannibalCafeRelayBuildSettings : IProcessSceneWithReport
{
    public int callbackOrder => 0;

    internal static string MainLobbyReleaseRelay()
    {
        string value = Environment.GetEnvironmentVariable("CANNIBALCAFE_RELAY_URL");
        return string.IsNullOrWhiteSpace(value) ? "https://sylvian.ddns.net/cannibalcafe" : value.Trim();
    }

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (report == null)
            return;

        bool developmentBuild = (report.summary.options & BuildOptions.Development) != 0;
        bool localTest = developmentBuild && FellowshipBuild.IsLocalTest(Environment.GetCommandLineArgs());
        string value = localTest ? OpenRouterChat.LocalRelayUrl : Environment.GetEnvironmentVariable("CANNIBALCAFE_RELAY_URL");
        // MainLobby's player ships with the project's public HTTPS game relay. It
        // exposes only the game API and never requires a token embedded in the APK.
        if (scene.path == "Assets/Scenes/MainLobby.unity" && !developmentBuild)
            value = MainLobbyReleaseRelay();
        if (string.IsNullOrWhiteSpace(value))
            return;

        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var client in root.GetComponentsInChildren<OpenRouterChat>(true))
            {
                if (!OpenRouterChat.TryConfigureBuildRelay(client, value, developmentBuild))
                    throw new BuildFailedException(developmentBuild
                        ? "CANNIBALCAFE_RELAY_URL must be a valid HTTP or HTTPS URL."
                        : "CANNIBALCAFE_RELAY_URL must be a valid HTTPS URL for a release build.");
            }
        }
    }
}
