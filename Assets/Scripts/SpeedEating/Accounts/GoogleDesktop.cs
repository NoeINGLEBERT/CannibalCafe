#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace CannibalCafe.SpeedEating
{
    // One authorization-code flow per click. Only Google's page asks for an
    // account. The game receives a single-use code at a loopback-only address.
    internal sealed class GoogleDesktop : IDisposable
    {
        const string Authorize = "https://accounts.google.com/o/oauth2/v2/auth";
        const string Token = "https://oauth2.googleapis.com/token";
        readonly string client, state = RandomValue(), nonce = RandomValue(), verifier = RandomValue();
        HttpListener listener;
        Task<HttpListenerContext> incoming;
        Uri callback;
        UnityWebRequest exchange;

        internal GoogleDesktop(string clientId) => client = clientId;

        static string Base64Url(byte[] value) =>
            Convert.ToBase64String(value).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        static string RandomValue()
        {
            using var generator = RandomNumberGenerator.Create();
            var buffer = new byte[32];
            generator.GetBytes(buffer);
            return Base64Url(buffer);
        }

        internal static string Challenge(string value)
        {
            using var hash = SHA256.Create();
            return Base64Url(hash.ComputeHash(Encoding.ASCII.GetBytes(value)));
        }

        internal string Begin()
        {
            if (listener != null || exchange != null) throw new InvalidOperationException();
            for (int attempt = 0; ; ++attempt)
            {
                var socket = new TcpListener(IPAddress.Loopback, 0);
                int port;
                try
                {
                    socket.Start();
                    port = ((IPEndPoint)socket.LocalEndpoint).Port;
                }
                finally { socket.Stop(); }
                callback = new Uri("http://127.0.0.1:" + port + "/");
                listener = new HttpListener { IgnoreWriteExceptions = true };
                listener.Prefixes.Add(callback.AbsoluteUri);
                try { listener.Start(); break; }
                catch (HttpListenerException) when (attempt < 2) { CloseListener(); }
            }
            incoming = listener.GetContextAsync();
            return Authorize + "?client_id=" + Uri.EscapeDataString(client) +
                "&redirect_uri=" + Uri.EscapeDataString(callback.AbsoluteUri) +
                "&response_type=code&scope=openid&prompt=select_account&access_type=online" +
                "&code_challenge_method=S256&code_challenge=" + Challenge(verifier) +
                "&state=" + state + "&nonce=" + nonce;
        }

        static void Respond(HttpListenerContext context, bool accepted, bool canceled = false)
        {
            // Fixed response, no reflected query parameters, scripts or external resources.
            var response = context.Response;
            response.StatusCode = accepted || canceled ? 200 : 400;
            response.ContentType = "text/html; charset=utf-8";
            response.Headers["Cache-Control"] = "no-store";
            response.Headers["Referrer-Policy"] = "no-referrer";
            response.Headers["Content-Security-Policy"] = "default-src 'none'; style-src 'unsafe-inline'; frame-ancestors 'none'";
            string message = canceled ? "Sign-in cancelled. You can close this tab and return to the game." :
                accepted ? "Return to the game to finish signing in. You can close this tab." :
                "This request was not accepted. Return to the game and try again.";
            var body = Encoding.UTF8.GetBytes("<!doctype html><meta charset=utf-8><title>Cannibal Café</title>" +
                "<body style='background:#210124;color:#f2f2e6;text-align:center;padding:15vh 1em;font:20px Georgia'>" +
                "<h1>Cannibal Café</h1><p>" + message + "</p></body>");
            try { response.Close(body, true); }
            catch (HttpListenerException) { /* A closed browser tab cannot cancel an accepted callback. */ }
        }

        internal bool Receive(out string code, out string error)
        {
            code = error = null;
            if (incoming == null || !incoming.IsCompleted) return false;
            var context = incoming.GetAwaiter().GetResult();
            var request = context.Request;
            var query = request.QueryString;
            if (request.HttpMethod != "GET" || !IPAddress.IsLoopback(request.RemoteEndPoint.Address) ||
                request.Url.GetLeftPart(UriPartial.Path) != callback.AbsoluteUri ||
                query.GetValues("state")?.Length != 1 || query["state"] != state)
            {
                Respond(context, false);
                incoming = listener.GetContextAsync();
                return false;
            }
            if (query["error"] == "access_denied") error = "Google sign-in cancelled";
            else if (query["error"] != null || query.GetValues("code")?.Length != 1 ||
                     string.IsNullOrWhiteSpace(query["code"]) || query["code"].Length > 4096)
                error = "Google did not return a sign-in code";
            else code = query["code"];
            Respond(context, code != null, query["error"] == "access_denied");
            CloseListener();
            return true;
        }

        internal UnityWebRequest Exchange(string code)
        {
            var post = UnityWebRequest.Post(Token, new Dictionary<string, string>
            {
                ["client_id"] = client, ["redirect_uri"] = callback.AbsoluteUri, ["code"] = code,
                ["code_verifier"] = verifier, ["grant_type"] = "authorization_code"
            });
            post.redirectLimit = 0;
            post.timeout = 20;
            return post;
        }

#pragma warning disable 0649 // Populated only by JsonUtility.
        [Serializable] sealed class Reply { public string id_token; }
        [Serializable] sealed class Claims { public string iss, aud, nonce; public long exp; }
#pragma warning restore 0649

        internal string BoundIdToken(string json)
        {
            // Only PlayFab verifies the signature and creates a game session.
            // Check that the Google response belongs to this particular request.
            try
            {
                string token = JsonUtility.FromJson<Reply>(json)?.id_token;
                if (string.IsNullOrEmpty(token) || token.Length > 16384) return null;
                string[] segments = token.Split('.');
                if (segments.Length != 3 || segments[0].Length == 0 || segments[2].Length == 0) return null;
                string encoded = segments[1].Replace('-', '+').Replace('_', '/');
                encoded = encoded.PadRight((encoded.Length + 3) / 4 * 4, '=');
                var value = JsonUtility.FromJson<Claims>(Encoding.UTF8.GetString(Convert.FromBase64String(encoded)));
                return value != null && value.nonce == nonce && value.aud == client &&
                    (value.iss == "https://accounts.google.com" || value.iss == "accounts.google.com") &&
                    value.exp > DateTimeOffset.UtcNow.ToUnixTimeSeconds() ? token : null;
            }
            catch (Exception ex) when (ex is ArgumentException or FormatException) { return null; }
        }

        internal bool Poll(out string token, out string error)
        {
            token = error = null;
            if (exchange == null)
            {
                if (!Receive(out string code, out error)) return false;
                if (error != null) return true;
                exchange = Exchange(code);
                exchange.SendWebRequest();
                return false;
            }
            if (!exchange.isDone) return false;
            if (exchange.result == UnityWebRequest.Result.Success)
                token = BoundIdToken(exchange.downloadHandler.text);
            if (token == null) error = "Google sign-in failed. Try again.";
            return true;
        }

        void CloseListener()
        {
            listener?.Close();
            listener = null;
            if (incoming != null && !incoming.IsCompleted)
                _ = incoming.ContinueWith(t => { _ = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
            incoming = null;
        }

        public void Dispose()
        {
            CloseListener();
            if (exchange == null) return;
            if (!exchange.isDone) exchange.Abort();
            exchange.Dispose();
            exchange = null;
        }
    }
}
#endif
