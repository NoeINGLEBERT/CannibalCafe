using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Scripting;

public class OpenRouterChat : MonoBehaviour
{
    public const string LocalRelayUrl = "http://127.0.0.1:17871";
    private const int SessionTimeoutSeconds = 6;
    private const int BioTimeoutSeconds = 48;
    private const int ReplyTimeoutSeconds = 12;
    private const int ConversationTimeoutSeconds = 78;

    [SerializeField, HideInInspector] private string buildRelayUrl;

    private string token;
    private string sessionRelayUrl;
    private double tokenExpiry;

    public IEnumerator GenerateBio(VillagerData character, Action<AiResult<string>> callback)
    {
        return RequestText("/v1/bio", new { character = CharacterPayload(character) }, BioTimeoutSeconds, callback);
    }

    public IEnumerator GenerateReply(VillagerData character, VillagerData player,
        IReadOnlyList<AiChatMessage> history, IReadOnlyList<AiConversation> memories, string message,
        Action<AiResult<string>> callback)
    {
        var payload = new
        {
            character = CharacterPayload(character),
            player = CharacterPayload(player),
            history = history ?? Array.Empty<AiChatMessage>(),
            memories = memories ?? Array.Empty<AiConversation>(),
            message
        };
        return RequestText("/v1/reply", payload, ReplyTimeoutSeconds, callback);
    }

    public IEnumerator GenerateConversations(IReadOnlyList<VillagerData> characters,
        IReadOnlyList<AiCharacterPair> pairs, Action<AiResult<List<AiConversation>>> callback)
    {
        var payload = new { characters = characters.Select(CharacterPayload).ToArray(), pairs };
        return Request("/v1/conversations", payload, ConversationTimeoutSeconds,
            (AiResult<RelayResponse> result) =>
            {
                if (!result.Success)
                {
                    callback(result.AsFailure<List<AiConversation>>());
                    return;
                }

                if (result.Value.conversations == null)
                {
                    callback(AiResult<List<AiConversation>>.Failed("Le service IA n’a renvoyé aucune conversation.",
                        statusCode: result.StatusCode, errorCode: "empty_conversations"));
                    return;
                }

                callback(AiResult<List<AiConversation>>.Succeeded(result.Value.conversations));
            });
    }

    internal IEnumerator RequestLines(string path, object payload, int count, int timeout,
        Action<AiResult<string[]>> callback)
    {
        return Request(path, payload, timeout, result =>
        {
            if (!result.Success)
            {
                callback(result.AsFailure<string[]>());
                return;
            }

            var lines = result.Value.lines;
            if (lines == null || lines.Length != count || lines.Any(string.IsNullOrWhiteSpace))
            {
                callback(AiResult<string[]>.Failed("Le service IA a renvoyé un dialogue incomplet.",
                    errorCode: "invalid_response"));
                return;
            }

            callback(AiResult<string[]>.Succeeded(lines));
        });
    }

    private IEnumerator RequestText(string path, object payload, int timeout, Action<AiResult<string>> callback)
    {
        return Request(path, payload, timeout, result =>
        {
            if (!result.Success)
            {
                callback(result.AsFailure<string>());
                return;
            }

            if (string.IsNullOrWhiteSpace(result.Value.text))
            {
                callback(AiResult<string>.Failed("Le service IA a renvoyé un message vide.",
                    statusCode: result.StatusCode, errorCode: "empty_text"));
                return;
            }

            callback(AiResult<string>.Succeeded(result.Value.text.Trim()));
        });
    }

    private IEnumerator Request(string path, object payload, int timeout, Action<AiResult<RelayResponse>> callback)
    {
        if (!TryNormalizeRelayUrl(GetRelayUrl(), out string relayUrl))
        {
            callback(AiResult<RelayResponse>.Failed("L’adresse du service IA manque ou est invalide.",
                relayUnavailable: true, errorCode: "invalid_service_url"));
            yield break;
        }

        string body = JsonConvert.SerializeObject(payload);
        for (int attempt = 0; attempt < 2; attempt++)
        {
            if (sessionRelayUrl != relayUrl || token == null || Time.realtimeSinceStartupAsDouble >= tokenExpiry)
            {
                AiResult<RelayResponse> session = null;
                yield return Post(relayUrl + "/v1/session", null, null, SessionTimeoutSeconds, result => session = result);

                if (session?.Success != true || string.IsNullOrWhiteSpace(session.Value.token) || session.Value.expiresIn <= 0)
                {
                    callback(AiResult<RelayResponse>.Failed(
                        session?.Error ?? "Le service IA a renvoyé une session invalide.", relayUnavailable: true,
                        statusCode: session?.StatusCode ?? 0, errorCode: session?.ErrorCode ?? "invalid_session_response"));
                    yield break;
                }

                token = session.Value.token;
                sessionRelayUrl = relayUrl;
                double lifetime = session.Value.expiresIn;
                tokenExpiry = Time.realtimeSinceStartupAsDouble + lifetime - Math.Min(15, lifetime / 2);
            }

            string requestToken = token;
            AiResult<RelayResponse> response = null;
            yield return Post(relayUrl + path, body, requestToken, timeout, result => response = result);
            if (response.StatusCode == 401 && attempt == 0)
            {
                if (token == requestToken)
                    token = null;
                continue;
            }

            callback(response);
            yield break;
        }
    }

    private static IEnumerator Post(string url, string json, string token, int timeout,
        Action<AiResult<RelayResponse>> callback)
    {
        using var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST);
        if (json != null)
        {
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            request.SetRequestHeader("Content-Type", "application/json");
        }
        request.downloadHandler = new DownloadHandlerBuffer();
        request.timeout = timeout;
        request.redirectLimit = 0;
        if (token != null)
            request.SetRequestHeader("Authorization", "Bearer " + token);

        UnityWebRequestAsyncOperation operation = null;
        try
        {
            operation = request.SendWebRequest();
        }
        catch (InvalidOperationException)
        {
            // Unity can disallow plain HTTP before dispatching a request.
        }

        if (operation == null)
        {
            callback(AiResult<RelayResponse>.Failed("Unity n’a pas pu lancer la requête vers le service IA.",
                relayUnavailable: true, errorCode: "request_not_started"));
            yield break;
        }

        yield return operation;

        long status = request.responseCode;
        if (request.result != UnityWebRequest.Result.Success)
        {
            bool unavailable = status <= 0 || status == 401 || status == 403 || status == 404 ||
                status == 429 || status >= 503;
            string error = status switch
            {
                <= 0 => "Le service IA est inaccessible ou a mis trop de temps à répondre.",
                401 or 403 => "Le service IA a refusé l’accès.",
                429 => "Le service IA est occupé. Réessaie dans un instant.",
                502 => "Le modèle n’a pas renvoyé une réponse utilisable.",
                >= 500 => "Le service IA est temporairement indisponible.",
                _ => $"Le service IA a refusé la requête (HTTP {status})."
            };
            string errorCode = status <= 0 ? "transport" : ReadHttpErrorCode(request.downloadHandler.text);
            callback(AiResult<RelayResponse>.Failed(error, unavailable, status, errorCode));
            yield break;
        }

        RelayResponse response = null;
        try
        {
            response = JsonConvert.DeserializeObject<RelayResponse>(request.downloadHandler.text);
        }
        catch (JsonException)
        {
            // Invalid upstream output is kept out of the conversation and the logs.
        }

        callback(response == null
            ? AiResult<RelayResponse>.Failed("Le service IA a renvoyé une réponse invalide.",
                statusCode: status, errorCode: "invalid_response")
            : AiResult<RelayResponse>.Succeeded(response, status));
    }

    private static string ReadHttpErrorCode(string body)
    {
        string code = null;
        try
        {
            code = (string)JObject.Parse(body ?? "")["error"];
        }
        catch (JsonException)
        {
        }
        catch (ArgumentException)
        {
        }

        return code is "backend_unavailable" or "body_timeout" or "body_too_large" or "busy" or
            "content_encoding_not_supported" or "daily_quota" or "expected_json" or "invalid_backend_response" or
            "invalid_body" or "invalid_client_address" or
            "invalid_json" or "invalid_model_response" or "invalid_payload" or "invalid_session" or
            "method_not_allowed" or "model_unavailable" or "not_found" or "relay_unavailable" or
            "session_quota" or "session_rate_limit" or "timeout" or "unauthorized" or "unexpected_body" or
            "unexpected_query" or "ip_daily_quota"
            ? code : "http_error";
    }

    private static object CharacterPayload(VillagerData villager)
    {
        return new
        {
            villager.index,
            name = villager.name ?? "",
            villager.age,
            gender = villager.gender ?? "",
            occupation = villager.occupation ?? "",
            location = villager.location ?? "",
            situations = villager.situations ?? "",
            relations = villager.relations ?? "",
            personalityTraits = villager.personalityTraits ?? new List<string>(),
            hexaco = new
            {
                HonestyHumility = villager.HonestyHumility.ToString(),
                Emotionality = villager.Emotionality.ToString(),
                Extraversion = villager.Extraversion.ToString(),
                Agreeableness = villager.Agreeableness.ToString(),
                Conscientiousness = villager.Conscientiousness.ToString(),
                Openness = villager.Openness.ToString()
            },
            hexacoTraitsMap = villager.hexacoTraitsMap ?? new Dictionary<HEXACO, string>(),
            bio = villager.bio ?? ""
        };
    }

    private string GetRelayUrl()
    {
#if UNITY_EDITOR
        string editorUrl = Environment.GetEnvironmentVariable("CANNIBALCAFE_DEV_URL");
        if (!string.IsNullOrWhiteSpace(editorUrl))
            return editorUrl;
#endif
        if (!string.IsNullOrWhiteSpace(buildRelayUrl))
            return buildRelayUrl;

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR && !CANNIBALCAFE_FELLOWSHIP
        // A Windows prototype built before the relay is deployed can opt in at launch.
        string runtimeUrl = Environment.GetEnvironmentVariable("CANNIBALCAFE_RELAY_URL");
        if (TryNormalizeRelayUrl(runtimeUrl, out string url) && new Uri(url).Scheme == Uri.UriSchemeHttps)
            return url;
#endif
        return Debug.isDebugBuild ? LocalRelayUrl : null;
    }

    internal static bool TryNormalizeRelayUrl(string value, out string url)
    {
        url = null;
        if (!Uri.TryCreate(value?.Trim(), UriKind.Absolute, out Uri uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp) ||
            string.IsNullOrWhiteSpace(uri.Host) || !string.IsNullOrEmpty(uri.UserInfo) ||
            !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
            return false;

        url = uri.AbsoluteUri.TrimEnd('/');
        return true;
    }

#if UNITY_EDITOR
    public static bool TryConfigureBuildRelay(OpenRouterChat client, string value, bool developmentBuild)
    {
        if (!TryNormalizeRelayUrl(value, out string url) ||
            (!developmentBuild && !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)))
            return false;

        client.buildRelayUrl = url;
        return true;
    }
#endif

    [Preserve]
    private sealed class RelayResponse
    {
        public string token;
        public int expiresIn;
        public string text;
        public string[] lines;
        public List<AiConversation> conversations;
    }
}

public sealed class AiResult<T>
{
    public bool Success { get; }
    public T Value { get; }
    public string Error { get; }
    internal bool RelayUnavailable { get; }
    internal long StatusCode { get; }
    internal string ErrorCode { get; }

    private AiResult(bool success, T value, string error, bool relayUnavailable, long statusCode, string errorCode)
    {
        Success = success;
        Value = value;
        Error = error;
        RelayUnavailable = relayUnavailable;
        StatusCode = statusCode;
        ErrorCode = errorCode;
    }

    internal static AiResult<T> Succeeded(T value, long statusCode = 0) => new(true, value, null, false, statusCode, null);

    internal static AiResult<T> Failed(string error, bool relayUnavailable = false, long statusCode = 0,
        string errorCode = "unspecified") =>
        new(false, default, error, relayUnavailable, statusCode, errorCode);

    internal AiResult<TValue> AsFailure<TValue>() =>
        AiResult<TValue>.Failed(Error, RelayUnavailable, StatusCode, ErrorCode);
}

[Serializable, Preserve]
public sealed class AiChatMessage
{
    public int senderIndex;
    public string text;
}

[Serializable]
public sealed class AiCharacterPair
{
    public int a;
    public int b;
}

[Serializable, Preserve]
public sealed class AiConversation
{
    public int a;
    public int b;
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public string aName;
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public string bName;
    public List<AiChatMessage> messages;
}
