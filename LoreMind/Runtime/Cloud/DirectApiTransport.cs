// DirectApiTransport sends the Server API key (sk_server_*) in the Authorization
// header. That key must never ship inside a game client, so this class only works
// in the Unity Editor (for testing) and in Dedicated Server builds (UNITY_SERVER).
// In game client builds a placeholder with the same name turns any use into a
// compile error that says what to do instead.
// https://docs.unity3d.com/Manual/platform-dependent-compilation.html
// https://docs.unity3d.com/Manual/dedicated-server.html
#if UNITY_EDITOR || UNITY_SERVER
using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using Peek.LoreMind.Core;
using Peek.LoreMind.Cloud.Data;

namespace Peek.LoreMind.Cloud
{
    /// <summary>
    /// Transport that calls the LoreMind API directly with a Server API key.
    ///
    /// Available only in the Unity Editor (EditorDirect testing) and in Dedicated
    /// Server builds (UNITY_SERVER), where the key stays on a machine you control.
    /// Game clients use <see cref="CustomBackendTransport"/> or your own
    /// <see cref="ILoreMindTransport"/> that routes through your backend.
    /// </summary>
    public class DirectApiTransport : ICancellableLoreMindTransport
    {
        private readonly string _baseUrl;
        private readonly string _serverApiKey;
        private readonly string _playerId;

        /// <inheritdoc/>
        public bool IsReady => !string.IsNullOrEmpty(_serverApiKey) && !string.IsNullOrEmpty(_playerId);

        /// <inheritdoc/>
        public event Action<NPCRespondRequest> OnRequestSending;

        /// <inheritdoc/>
        public event Action<NPCResponse> OnResponseReceived;

        /// <inheritdoc/>
        public event Action<Exception> OnTransportError;

        /// <summary>
        /// Creates a new DirectApiTransport for calling LoreMind API directly.
        /// </summary>
        /// <param name="baseUrl">
        /// Base URL for the LoreMind API (e.g., https://loremind.peekgames.dev/api/loremind/v1).
        /// Throws <see cref="ArgumentException"/> unless it is https without a user name or
        /// password (http is accepted only for localhost in the Editor and Development Builds).
        /// </param>
        /// <param name="serverApiKey">Server API key (sk_server_*). Surrounding whitespace is ignored.</param>
        /// <param name="playerId">
        /// Default player ID for rate limiting and memory, used when a request has no
        /// <c>playerId</c> of its own. On a dedicated server serving many players, set
        /// <c>request.playerId</c> per call (from your own authenticated session) and
        /// share one transport. <see cref="IsReady"/> is true only when this default is set.
        /// </param>
        public DirectApiTransport(string baseUrl, string serverApiKey, string playerId)
        {
            if (string.IsNullOrWhiteSpace(baseUrl))
                throw new ArgumentException("Base URL cannot be null or empty", nameof(baseUrl));

            // The server key is sent to this URL: https only (http to localhost only in
            // the Editor and Development Builds), no user name or password.
            // https://docs.unity3d.com/ScriptReference/Debug-isDebugBuild.html
            string urlProblem = LoreMindUrlPolicy.Validate(baseUrl, allowLoopbackHttp: Debug.isDebugBuild);
            if (urlProblem != null)
                throw new ArgumentException($"Base URL is not allowed: {urlProblem}", nameof(baseUrl));

            _baseUrl = LoreMindUrlPolicy.Canonicalize(baseUrl);
            _serverApiKey = serverApiKey?.Trim() ?? "";
            _playerId = playerId ?? "";

            LoreMindLogger.LogDebug(LogCategory.Lore,
                "[DirectApiTransport] Initialized for direct API access");
        }

        /// <inheritdoc/>
        public Task<NPCResponse> SendRequestAsync(NPCRespondRequest request)
        {
            return SendRequestAsync(request, CancellationToken.None);
        }

        /// <inheritdoc/>
        public async Task<NPCResponse> SendRequestAsync(NPCRespondRequest request, CancellationToken cancellationToken)
        {
            if (request == null)
                return CreateErrorResponse(LoreMindErrorCodes.ValidationError, "Request is null");

            if (string.IsNullOrEmpty(_serverApiKey))
            {
                LoreMindLogger.LogError(LogCategory.Lore,
                    "[DirectApiTransport] Server API key not configured. In the Editor, set it in " +
                    "Window > LoreMind > Control Panel > Project tab. On a dedicated server, pass it to the constructor.");
                return CreateErrorResponse(LoreMindErrorCodes.ConfigError, "Server API key not configured");
            }

            // The request's own playerId wins, so a dedicated server can share one
            // transport between players; the constructor's player is the default.
            if (string.IsNullOrEmpty(request.playerId))
                request.playerId = _playerId;

            if (string.IsNullOrEmpty(request.playerId))
            {
                LoreMindLogger.LogError(LogCategory.Lore,
                    "[DirectApiTransport] No player ID: set request.playerId or pass one to the constructor.");
                return CreateErrorResponse(LoreMindErrorCodes.ConfigError, "Player ID not set");
            }

            // Checked here, not only in LoreMindNPC, so a direct caller cannot widen the
            // NPC's knowledge with a null tag (an empty array means "no filter"), and a
            // history message the server would refuse (HTTP 400) is caught before sending.
            string requestError = NpcRequestSerializer.ValidateRequest(request);
            if (requestError != null)
            {
                LoreMindLogger.LogError(LogCategory.Lore, $"[DirectApiTransport] {requestError}");
                return CreateErrorResponse(LoreMindErrorCodes.ValidationError, requestError);
            }

            try
            {
                OnRequestSending?.Invoke(request);
            }
            catch (Exception ex)
            {
                LoreMindLogger.LogWarning(LogCategory.Lore,
                    $"[DirectApiTransport] OnRequestSending handler error: {ex.Message}");
            }

            try
            {
                string jsonBody = BuildRequestJson(request);

                // A 503 "Lore unavailable" with Retry-After is retried as the server asks;
                // everything else comes straight back (see LoreMindRequestPolicy).
                var response = await LoreMindRequestPolicy.SendWithRetryAsync(
                    () => SendOnceAsync(jsonBody, cancellationToken),
                    seconds => LoreMindRequestPolicy.WaitSecondsAsync(seconds, cancellationToken),
                    cancellationToken);

                try
                {
                    OnResponseReceived?.Invoke(response);
                }
                catch (Exception ex)
                {
                    LoreMindLogger.LogWarning(LogCategory.Lore,
                        $"[DirectApiTransport] OnResponseReceived handler error: {ex.Message}");
                }

                return response;
            }
            catch (Exception ex)
            {
                try
                {
                    OnTransportError?.Invoke(ex);
                }
                catch (Exception handlerEx)
                {
                    LoreMindLogger.LogWarning(LogCategory.Lore,
                        $"[DirectApiTransport] OnTransportError handler error: {handlerEx.Message}");
                }

                LoreMindLogger.LogError(LogCategory.Lore,
                    $"[DirectApiTransport] Transport error: {ex.Message}");

                return CreateErrorResponse(LoreMindErrorCodes.TransportError, ex.Message);
            }
        }

        internal UnityWebRequest CreateRequest(string jsonBody)
        {
            var webRequest = new UnityWebRequest($"{_baseUrl}/npc/interact", "POST");
            try
            {
                webRequest.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(jsonBody));
                webRequest.downloadHandler = new DownloadHandlerBuffer();
                webRequest.SetRequestHeader("Authorization", $"Bearer {_serverApiKey}");
                webRequest.SetRequestHeader("Content-Type", "application/json");
                webRequest.SetRequestHeader("X-API-Version", "1");
                LoreMindHttp.ApplySecurityDefaults(webRequest);
                // The first request after a period of inactivity can take minutes.
                webRequest.timeout = LoreMindRequestPolicy.RequestTimeoutSeconds;
                return webRequest;
            }
            catch
            {
                webRequest.Dispose();
                throw;
            }
        }

        private async Task<LoreMindRequestPolicy.Attempt> SendOnceAsync(string jsonBody, CancellationToken cancellationToken)
        {
            using (UnityWebRequest webRequest = CreateRequest(jsonBody))
            {
                var outcome = await LoreMindHttp.SendAsync(webRequest, LoreMindRequestPolicy.MaxResponseBytes, cancellationToken);

                if (outcome == LoreMindHttp.Outcome.Cancelled)
                    return new LoreMindRequestPolicy.Attempt(0, LoreMindRequestPolicy.CancelledResponse());

                if (outcome == LoreMindHttp.Outcome.TooLarge)
                {
                    LoreMindLogger.LogError(LogCategory.Lore,
                        $"[DirectApiTransport] Response larger than {LoreMindRequestPolicy.MaxResponseBytes} bytes; stopped reading it.");
                    return new LoreMindRequestPolicy.Attempt(webRequest.responseCode, CreateErrorResponse(
                        LoreMindErrorCodes.ResponseTooLarge, "The server's response was too large."));
                }

                if (webRequest.result != UnityWebRequest.Result.Success)
                {
                    var attempt = LoreMindHttpErrors.MapAttempt(
                        webRequest.responseCode,
                        webRequest.downloadHandler?.text,
                        webRequest.GetResponseHeader("Retry-After"),
                        webRequest.error,
                        DateTimeOffset.UtcNow,
                        keepKnownCodes: false);

                    LoreMindHttpErrors.LogFailure("DirectApiTransport", webRequest.responseCode, attempt.Response);
                    return attempt;
                }

                var response = ParseResponse(webRequest.downloadHandler.text);
                if (response == null)
                {
                    LoreMindLogger.LogError(LogCategory.Lore,
                        "[DirectApiTransport] The server's response could not be parsed.");
                    return new LoreMindRequestPolicy.Attempt(webRequest.responseCode, CreateErrorResponse(
                        LoreMindErrorCodes.ParseError, "The server's response could not be parsed."));
                }

                if (response.success)
                {
                    LoreMindLogger.LogDebug(LogCategory.Lore,
                        "[DirectApiTransport] Response generated successfully");
                    LoreMindServerWarnings.Log("DirectApiTransport", response);
                }

                return new LoreMindRequestPolicy.Attempt(webRequest.responseCode, response);
            }
        }

        internal string BuildRequestJson(NPCRespondRequest request)
        {
            return NpcRequestSerializer.Serialize(request);
        }

        internal NPCResponse ParseResponse(string json)
        {
            if (string.IsNullOrEmpty(json))
                return null;

            try
            {
                return JsonUtility.FromJson<NPCResponse>(json);
            }
            catch (ArgumentException ex)
            {
                LoreMindLogger.LogWarning(LogCategory.Lore,
                    $"[DirectApiTransport] Failed to parse response: {ex.Message}");
                return null;
            }
        }

        private static NPCResponse CreateErrorResponse(string error, string message, int retryAfter = 0)
        {
            return new NPCResponse
            {
                success = false,
                error = error,
                message = message,
                retryAfter = retryAfter
            };
        }
    }
}
#else
using System;
using System.Threading;
using System.Threading.Tasks;
using Peek.LoreMind.Cloud.Data;

namespace Peek.LoreMind.Cloud
{
    /// <summary>
    /// Compile errors shown when game client code uses an API that needs the Server API key.
    /// </summary>
    internal static class ServerKeyApiMessages
    {
        internal const string DirectApiTransportUnavailable =
            "DirectApiTransport is not available in game builds: the Server API key must never ship in a game. " +
            "Send NPC requests through your backend with CustomBackendTransport (transport mode CustomBackend or SetInCode), " +
            "or keep this code inside #if UNITY_EDITOR || UNITY_SERVER.";

        internal const string SetServerMediatedAuthUnavailable =
            "LoreService.SetServerMediatedAuth is not available in game builds: the Server API key must never ship in a game. " +
            "Use LoreMindNPC with transport mode CustomBackend, so your backend adds the key, " +
            "or keep this code inside #if UNITY_EDITOR || UNITY_SERVER.";
    }

    /// <summary>
    /// Not available in game client builds: the Server API key must never ship in a
    /// game. Send NPC requests through your backend with
    /// <see cref="CustomBackendTransport"/>, or keep code that uses this class inside
    /// <c>#if UNITY_EDITOR || UNITY_SERVER</c>.
    /// </summary>
    [Obsolete(ServerKeyApiMessages.DirectApiTransportUnavailable, true)]
    public class DirectApiTransport : ICancellableLoreMindTransport
    {
        /// <inheritdoc/>
        public bool IsReady => false;

        /// <inheritdoc/>
        public event Action<NPCRespondRequest> OnRequestSending { add { } remove { } }

        /// <inheritdoc/>
        public event Action<NPCResponse> OnResponseReceived { add { } remove { } }

        /// <inheritdoc/>
        public event Action<Exception> OnTransportError { add { } remove { } }

        /// <summary>Not available in game client builds. The key is not kept.</summary>
        public DirectApiTransport(string baseUrl, string serverApiKey, string playerId)
        {
        }

        /// <inheritdoc/>
        public Task<NPCResponse> SendRequestAsync(NPCRespondRequest request)
        {
            return SendRequestAsync(request, CancellationToken.None);
        }

        /// <inheritdoc/>
        public Task<NPCResponse> SendRequestAsync(NPCRespondRequest request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new NPCResponse
            {
                success = false,
                error = LoreMindErrorCodes.ConfigError,
                message = ServerKeyApiMessages.DirectApiTransportUnavailable
            });
        }
    }
}
#endif
