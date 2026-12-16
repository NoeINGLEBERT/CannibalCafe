using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using UnityEngine;

namespace CannibalCafe.SpeedEating
{
    [Serializable]
    internal sealed class GoogleIdentity
    {
        public string desktopClientId = "";
        public string desktopConnectionId = "";
        public string webClientId = "";
        public string iosClientId = "";
        public string connectionId = "";

        static bool Client(string id) => id != null && id.Length <= 256 &&
            Regex.IsMatch(id, @"\A[0-9]+-[a-zA-Z0-9_-]+\.apps\.googleusercontent\.com\z");

        static bool ConnectionName(string name) =>
            !string.IsNullOrWhiteSpace(name) && name.Length <= 100 && name.Trim() == name;

        internal bool Supports(RuntimePlatform platform) => platform switch
        {
            RuntimePlatform.WindowsPlayer => Client(desktopClientId) && ConnectionName(desktopConnectionId),
            RuntimePlatform.Android => Client(webClientId) && ConnectionName(connectionId),
            RuntimePlatform.IPhonePlayer => Client(webClientId) && Client(iosClientId) && ConnectionName(connectionId),
            _ => false
        };

        internal string Connection => Application.platform == RuntimePlatform.WindowsPlayer
            ? desktopConnectionId : connectionId;

        internal static GoogleIdentity Load()
        {
            try
            {
                var asset = Resources.Load<TextAsset>("GoogleSignIn");
                string json = asset ? asset.text : "";
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
                // A tester can enable the shipped player using only the two public
                // identifiers. Neither the issuer nor the token endpoint is configurable.
                string path = Path.Combine(Application.dataPath, "..", "CannibalCafe.Google.json");
                if (File.Exists(path)) json = File.ReadAllText(path);
#endif
                var config = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<GoogleIdentity>(json);
                return config != null && config.Supports(Application.platform) ? config : null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                Debug.LogWarning("Check the Google sign-in configuration. E-mail sign-in is still available.");
                return null;
            }
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        internal const string Bridge = "com.blackstarstudio.cannibalcafe.CafeAccounts";
#elif UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void CCSignIn(string receiver, string request, string client, string server);
        [DllImport("__Internal")] static extern void CCSignOut();
        [DllImport("__Internal")] static extern void CCOpenURL(string url);
#endif

        public bool StartMobile(string receiver, string request)
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
#if UNITY_ANDROID
            using var bridge = new AndroidJavaClass(Bridge);
            bridge.CallStatic("signIn", receiver, request, webClientId);
#else
            Application.deepLinkActivated -= CCOpenURL;
            Application.deepLinkActivated += CCOpenURL;
            CCSignIn(receiver, request, iosClientId, webClientId);
#endif
            return true;
#else
            return false;
#endif
        }

        public static void SignOut()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var bridge = new AndroidJavaClass(Bridge);
                bridge.CallStatic("signOut");
            }
            catch (AndroidJavaException) { Debug.LogWarning("Google sign-out unavailable."); }
#elif UNITY_IOS && !UNITY_EDITOR
            Application.deepLinkActivated -= CCOpenURL;
            CCSignOut();
#endif
        }
    }
}
