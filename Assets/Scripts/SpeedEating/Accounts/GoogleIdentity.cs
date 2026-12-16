using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace CannibalCafe.SpeedEating
{
    [Serializable]
    internal sealed class GoogleIdentity
    {
        public string webClientId = "";
        public string iosClientId = "";
        public string connectionId = "";
        public static string Connection { get; private set; }

#if UNITY_ANDROID && !UNITY_EDITOR
        internal const string Bridge = "com.blackstarstudio.cannibalcafe.CafeAccounts";
#elif UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void CCSignIn(string receiver, string request, string client, string server);
        [DllImport("__Internal")] static extern void CCSignOut();
        [DllImport("__Internal")] static extern void CCOpenURL(string url);
#endif

        public static bool Start(string receiver, string request)
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            var file = Resources.Load<TextAsset>("GoogleSignIn");
            if (file == null) return false;
            var settings = JsonUtility.FromJson<GoogleIdentity>(file.text);
            if (settings == null || string.IsNullOrWhiteSpace(settings.webClientId) ||
                string.IsNullOrWhiteSpace(settings.connectionId)) return false;
            Connection = settings.connectionId;
#if UNITY_ANDROID
            using var bridge = new AndroidJavaClass(Bridge);
            bridge.CallStatic("signIn", receiver, request, settings.webClientId);
#else
            if (string.IsNullOrWhiteSpace(settings.iosClientId)) return false;
            Application.deepLinkActivated -= CCOpenURL;
            Application.deepLinkActivated += CCOpenURL;
            CCSignIn(receiver, request, settings.iosClientId, settings.webClientId);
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
