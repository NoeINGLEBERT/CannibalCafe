#if CANNIBALCAFE_TEST_PLAYER && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace CannibalCafe.SpeedEating
{
    // All values are synthetic. Exercise the player's loopback server without
    // opening a browser, sending anything to Google or signing into PlayFab.
    internal static class GoogleDesktopChecks
    {
        const string Client = "1234-cafe.apps.googleusercontent.com";

        static void Check(bool ok, string step)
        {
            if (!ok) throw new InvalidOperationException("Desktop sign-in check: " + step);
        }

        static string Claim(string client, string nonce, long expiry)
        {
            string json = "{\"iss\":\"https://accounts.google.com\",\"aud\":\"" + client +
                "\",\"nonce\":\"" + nonce + "\",\"exp\":" + expiry + "}";
            string data = Convert.ToBase64String(Encoding.UTF8.GetBytes(json))
                .TrimEnd('=').Replace('+', '-').Replace('/', '_');
            return "{\"id_token\":\"test." + data + ".dummy\"}";
        }

        static int Callback(string target)
        {
            var uri = new Uri(target);
            Check(uri.IsLoopback && uri.Host == "127.0.0.1" && uri.Scheme == "http", "local callback");
            var request = (HttpWebRequest)WebRequest.Create(uri);
            request.Proxy = null;
            request.AllowAutoRedirect = false;
            request.Timeout = 4000;
            HttpWebResponse response;
            try { response = (HttpWebResponse)request.GetResponse(); }
            catch (WebException e) when (e.Response is HttpWebResponse error) { response = error; }
            using (response) return (int)response.StatusCode;
        }

        internal static IEnumerator Run()
        {
            var settings = new GoogleIdentity { desktopConnectionId = "google-windows", connectionId = "google" };
            Check(!settings.Supports(RuntimePlatform.WindowsPlayer), "missing credentials");
            settings.desktopClientId = Client;
            Check(settings.Supports(RuntimePlatform.WindowsPlayer) && !settings.Supports(RuntimePlatform.Android),
                "separate desktop audience");
            settings.webClientId = Client;
            Check(settings.Supports(RuntimePlatform.Android) && !settings.Supports(RuntimePlatform.IPhonePlayer),
                "separate iOS client");
            // RFC 7636, appendix B.
            Check(GoogleDesktop.Challenge("dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk") ==
                "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM", "PKCE S256");
            string previous = null;
            foreach (bool cancel in new[] { false, true })
            {
                using var login = new GoogleDesktop(Client);
                var url = new Uri(login.Begin());
                var query = url.Query.Substring(1).Split('&').Select(q => q.Split('='))
                    .ToDictionary(pair => pair[0], pair => Uri.UnescapeDataString(pair[1]));
                string state = query["state"], nonce = query["nonce"], target = query["redirect_uri"];
                Check(url.Scheme == "https" && url.Host == "accounts.google.com" &&
                    query["code_challenge_method"] == "S256" && query["scope"] == "openid" &&
                    query["client_id"] == Client && state != previous && state != nonce && state.Length > 32,
                    "independent request");
                previous = state;
                long expires = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 1800;
                Check(login.BoundIdToken(Claim(Client, nonce, expires)) != null &&
                    login.BoundIdToken(Claim("other", nonce, expires)) == null &&
                    login.BoundIdToken(Claim(Client, "stale", expires)) == null &&
                    login.BoundIdToken(Claim(Client, nonce, 0)) == null &&
                    login.BoundIdToken("{}") == null, "token binding");

                foreach (bool valid in new[] { false, true })
                {
                    string address = target + "?state=" + (valid ? state : "wrong") +
                        (cancel ? "&error=access_denied" : "&code=dummy");
                    var reply = Task.Run(() => Callback(address));
                    float end = Time.realtimeSinceStartup + 6;
                    bool received = false;
                    string code = null, error = null;
                    while (Time.realtimeSinceStartup < end && !reply.IsCompleted)
                    {
                        if (!received) received = login.Receive(out code, out error);
                        yield return null;
                    }
                    Check(reply.IsCompleted, "callback timeout");
                    int status = reply.GetAwaiter().GetResult();
                    Check(received == valid && status == (valid ? 200 : 400), "state validation");
                    if (!valid) continue;
                    Check(!login.Receive(out _, out _), "single use");
                    if (cancel) Check(error != null && code == null, "cancel response");
                    else
                    {
                        Check(code == "dummy" && error == null, "authorization code");
                        using var request = login.Exchange(code);
                        string body = Encoding.UTF8.GetString(request.uploadHandler.data);
                        string verifier = body.Split('&').First(v => v.StartsWith("code_verifier=")).Split('=')[1];
                        Check(GoogleDesktop.Challenge(Uri.UnescapeDataString(verifier)) == query["code_challenge"] &&
                            request.uri.Host == "oauth2.googleapis.com" && request.method == "POST" &&
                            request.redirectLimit == 0 && !body.Contains("client_secret"), "exchange parameters");
                    }
                }
            }
            Debug.Log("DINNER DESKTOP OIDC LOCAL PASSED");
        }
    }
}
#endif
