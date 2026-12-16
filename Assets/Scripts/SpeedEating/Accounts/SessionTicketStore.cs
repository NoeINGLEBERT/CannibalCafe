using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace CannibalCafe.SpeedEating
{
    // The local hint only selects a form. A PlayFab call must validate every restored ticket.
    internal static class SessionTicketStore
    {
        const string Saved = "SpeedEating.session";
        const string LastAccount = "SpeedEating.lastAccount";

        static string Fingerprint(string email, string salt)
        {
            using var sha = SHA256.Create();
            return salt + Convert.ToBase64String(sha.ComputeHash(
                Encoding.UTF8.GetBytes(salt + email.ToLowerInvariant())));
        }

        public static bool Recognizes(string email)
        {
            string stored = PlayerPrefs.GetString(LastAccount);
            return stored.Length > 32 && stored == Fingerprint(email, stored.Substring(0, 32));
        }

        public static string Load()
        {
            var stored = PlayerPrefs.GetString(Saved);
            if (string.IsNullOrEmpty(stored)) return null;
            try
            {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
                return Encoding.UTF8.GetString(Protect(Convert.FromBase64String(stored), false));
#elif UNITY_ANDROID && !UNITY_EDITOR
                using var bridge = new AndroidJavaClass(GoogleIdentity.Bridge);
                return bridge.CallStatic<string>("decrypt", stored);
#elif UNITY_IOS && !UNITY_EDITOR
                return CCReadTicket();
#else
                return null;
#endif
            }
            catch (Exception)
            {
                Debug.LogWarning("Cannot restore this session. Please sign in again.");
                return null;
            }
        }

        public static void Save(string ticket, string email)
        {
            PlayerPrefs.DeleteKey(Saved);
            if (!string.IsNullOrEmpty(email))
                PlayerPrefs.SetString(LastAccount, Fingerprint(email, Guid.NewGuid().ToString("N")));
            try
            {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
                PlayerPrefs.SetString(Saved, Convert.ToBase64String(Protect(Encoding.UTF8.GetBytes(ticket), true)));
#elif UNITY_ANDROID && !UNITY_EDITOR
                using var bridge = new AndroidJavaClass(GoogleIdentity.Bridge);
                PlayerPrefs.SetString(Saved, bridge.CallStatic<string>("encrypt", ticket));
#elif UNITY_IOS && !UNITY_EDITOR
                if (CCSaveTicket(ticket) == 0) PlayerPrefs.SetString(Saved, "keychain");
                else Debug.LogWarning("Keychain unavailable. Please sign in again next time.");
#endif
            }
            catch (Exception)
            {
                Debug.LogWarning("Secure storage unavailable. Please sign in again next time.");
            }
            PlayerPrefs.Save();
        }

        public static void Clear()
        {
            PlayerPrefs.DeleteKey(Saved);
            PlayerPrefs.Save();
#if UNITY_IOS && !UNITY_EDITOR
            CCSaveTicket("");
#endif
        }

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern string CCReadTicket();
        [DllImport("__Internal")] static extern int CCSaveTicket(string ticket);
#elif UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        [StructLayout(LayoutKind.Sequential)]
        struct Blob { public int size; public IntPtr bytes; }

        [DllImport("crypt32.dll")] static extern bool CryptProtectData(ref Blob data, IntPtr description,
            IntPtr entropy, IntPtr reserved, IntPtr prompt, uint flags, out Blob result);
        [DllImport("crypt32.dll")] static extern bool CryptUnprotectData(ref Blob data, IntPtr description,
            IntPtr entropy, IntPtr reserved, IntPtr prompt, uint flags, out Blob result);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr memory);

        static byte[] Protect(byte[] bytes, bool encrypt)
        {
            var handle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            Blob result = default;
            try
            {
                var input = new Blob { size = bytes.Length, bytes = handle.AddrOfPinnedObject() };
                var none = IntPtr.Zero;
                bool ok = encrypt
                    ? CryptProtectData(ref input, none, none, none, none, 1, out result)
                    : CryptUnprotectData(ref input, none, none, none, none, 1, out result);
                if (!ok) throw new CryptographicException();
                var output = new byte[result.size];
                Marshal.Copy(result.bytes, output, 0, output.Length);
                return output;
            }
            finally
            {
                handle.Free();
                if (result.bytes != IntPtr.Zero) LocalFree(result.bytes);
            }
        }
#endif
    }
}
