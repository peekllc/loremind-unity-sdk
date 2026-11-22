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
    /// Transport that routes requests through your custom backend.
    /// Your backend authenticates the player and forwards requests to the LoreMind API.
    ///
    /// This transport works in both Editor and production builds.
    ///
    /// Your backend endpoint should:
    /// 1. Receive the NPCRespondRequest JSON
    /// 2. Authenticate the player from the player session token this transport sends
    ///    (see <see cref="AuthTokenProvider"/>), and derive the playerId from that token,
    ///    never from the request body
    /// 3. Add Authorization: Bearer sk_server_xxx (from your server's environment)
    /// 4. Forward to https://loremind.peekgames.dev/api/loremind/v1/npc/interact
    /// 5. Return LoreMind's status code, JSON body and Retry-After header unchanged
    ///
    /// The first request after a period of inactivity can take minutes. Your backend's
    /// own timeout for the LoreMind call (and any proxy or load balancer in front of
    /// it) must be at least <see cref="LoreMindRequestPolicy.RequestTimeoutSeconds"/>
    /// (600 s). A 503 carrying Retry-After (header or body <c>retryAfter</c>) is retried
    /// by this transport, as for DirectApiTransport. Never answer with substitute
    /// dialogue on an error.
    ///
    /// Error responses are mapped by HTTP status to <see cref="LoreMindErrorCodes"/>
    /// exactly as for a direct LoreMind call, keeping the backend's message. A body
    /// whose <c>error</c> is already one of the SDK's codes is kept unchanged.
    /// </summary>
    public class CustomBackendTransport : ICancellableLoreMindTransport
    {
        private readonly string _backendUrl;
        private readonly int _timeoutSeconds;

        /// <summary>
        /// Default player-token provider for every CustomBackendTransport that has no
        /// <see cref="AuthTokenProvider"/> of its own, including the ones LoreMindNPC
        /// creates from the project settings. Set it once after your player signs in:
        /// <code>
        /// CustomBackendTransport.DefaultAuthTokenProvider = () => MyAuth.GetSessionTokenAsync();
        /// </code>
        /// </summary>
        public static Func<Task<string>> DefaultAuthTokenProvider { get; set; }

        /// <summary>
        /// Default request hook for every CustomBackendTransport that has no
        /// <see cref="ConfigureRequest"/> of its own. Use it for extra headers your
        /// backend needs (for example a PlayFab X-Authorization header).
        /// </summary>
        public static Action<UnityWebRequest> DefaultConfigureRequest { get; set; }

        /// <summary>
        /// Returns the signed-in player's session token. The transport calls it before
        /// every attempt and sends <c>Authorization: Bearer &lt;token&gt;</c>, so your
        /// backend can authenticate the player. If it throws or returns an empty token,
        /// the request is not sent and fails with <see cref="LoreMindErrorCodes.AuthFailed"/>.
        /// Falls back to <see cref="DefaultAuthTokenProvider"/> when null.
        /// </summary>
        public Func<Task<string>> AuthTokenProvider { get; set; }

        /// <summary>
        /// Called with each request just before it is sent, after the built-in headers
        /// are set. Falls back to <see cref="DefaultConfigureRequest"/> when null.
        /// </summary>
        public Action<UnityWebRequest> ConfigureRequest { get; set; }

        // Why the backend URL was refused, or null when it is allowed (or empty)
        private readonly string _urlProblem;

        /// <inheritdoc/>
        public bool IsReady => !string.IsNullOrEmpty(_backendUrl) && _urlProblem == null;

        /// <inheritdoc/>
        public event Action<NPCRespondRequest> OnRequestSending;

        /// <inheritdoc/>
        public event Action<NPCResponse> OnResponseReceived;

        /// <inheritdoc/>
        public event Action<Exception> OnTransportError;

        /// <summary>
        /// Creates a new CustomBackendTransport.
        /// </summary>
        /// <param name="backendUrl">
        /// Your backend endpoint URL (e.g., https://myserver.com/api/loremind). The
        /// player's session token is sent to it, so it must be https without a user name
        /// or password; plain http is accepted only for localhost in the Editor and in
        /// Development Builds (<see cref="Debug.isDebugBuild"/>). Any other URL leaves
        /// the transport not ready: every request then fails with CONFIG_ERROR and
        /// nothing is sent.
        /// </param>
        /// <param name="timeoutSeconds">
        /// Request timeout in seconds (default: <see cref="LoreMindRequestPolicy.RequestTimeoutSeconds"/>, 600).
        /// Keep it at least that long so a slow first reply is not cut off.
        /// </param>
        public CustomBackendTransport(string backendUrl, int timeoutSeconds = LoreMindRequestPolicy.RequestTimeoutSeconds)
        {
            _timeoutSeconds = timeoutSeconds;

            if (string.IsNullOrWhiteSpace(backendUrl))
            {
                LoreMindLogger.LogWarning(LogCategory.Lore,
                    "[CustomBackendTransport] Backend URL is empty. Configure it in LoreMind > Control Panel.");
                _backendUrl = "";
                return;
            }

            // https://docs.unity3d.com/ScriptReference/Debug-isDebugBuild.html (true in the Editor)
            _urlProblem = LoreMindUrlPolicy.Validate(backendUrl, allowLoopbackHttp: Debug.isDebugBuild);
            if (_urlProblem != null)
            {
                _backendUrl = backendUrl.Trim();
                LoreMindLogger.LogError(LogCategory.Lore,
                    $"[CustomBackendTransport] Backend URL '{LoreMindUrlPolicy.RedactForLog(_backendUrl)}' is not allowed: " +
                    $"{_urlProblem} Use an https URL. No request will be sent.");
                return;
            }

            // Requests go to exactly the address that was validated
            _backendUrl = LoreMindUrlPolicy.Canonicalize(backendUrl);

            LoreMindLogger.LogDebug(LogCategory.Lore,
                $"[CustomBackendTransport] Initialized with backend: {_backendUrl}");
        }

        /// <inheritdoc/>
        public Task<NPCResponse> SendRequestAsync(NPCRespondRequest request)
        {
            return SendRequestAsync(request, CancellationToken.None);
        }

        /// <inheritdoc/>
        public async Task<NPCResponse> SendRequestAsync(NPCRespondRequest request, CancellationToken cancellationToken)
        {
            if (_urlProblem != null)
            {
                return CreateErrorResponse(LoreMindErrorCodes.ConfigError,
                    $"Backend URL is not allowed: {_urlProblem} Use an https URL.");
            }

            if (!IsReady)
            {
                LoreMindLogger.LogError(LogCategory.Lore,
                    "[CustomBackendTransport] Backend URL not configured. " +
                    "Set it in LoreMind > Control Panel > Project tab.");
                return CreateErrorResponse(LoreMindErrorCodes.ConfigError, "Backend URL not configured");
            }

            if (request == null)
                return CreateErrorResponse(LoreMindErrorCodes.ValidationError, "Request is null");

            // Checked here, not only in LoreMindNPC, so a direct caller cannot widen the
            // NPC's knowledge with a null tag (an empty array means "no filter"), and a
            // history message the server would refuse (HTTP 400) is caught before sending.
            string requestError = NpcRequestSerializer.ValidateRequest(request);
            if (requestError != null)
            {
                LoreMindLogger.LogError(LogCategory.Lore, $"[CustomBackendTransport] {requestError}");
                return CreateErrorResponse(LoreMindErrorCodes.ValidationError, requestError);
            }

            try
            {
                OnRequestSending?.Invoke(request);
            }
            catch (Exception ex)
            {
                LoreMindLogger.LogWarning(LogCategory.Lore,
                    $"[CustomBackendTransport] OnRequestSending handler error: {ex.Message}");
            }

            try
            {
                string jsonBody = BuildRequestJson(request);

                // A 503 with Retry-After (header or body retryAfter) is retried as the
                // backend asks; everything else comes straight back (see LoreMindRequestPolicy).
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
                        $"[CustomBackendTransport] OnResponseReceived handler error: {ex.Message}");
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
                        $"[CustomBackendTransport] OnTransportError handler error: {handlerEx.Message}");
                }

                LoreMindLogger.LogError(LogCategory.Lore,
                    $"[CustomBackendTransport] Transport error: {ex.Message}");

                return CreateErrorResponse(LoreMindErrorCodes.TransportError, ex.Message);
            }
        }

        internal UnityWebRequest CreateRequest(string jsonBody)
        {
            return CreateRequest(jsonBody, null);
        }

        internal UnityWebRequest CreateRequest(string jsonBody, string authToken)
        {
            var webRequest = new UnityWebRequest(_backendUrl, "POST");
            try
            {
                webRequest.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(jsonBody));
                webRequest.downloadHandler = new DownloadHandlerBuffer();
                webRequest.SetRequestHeader("Content-Type", "application/json");
                if (!string.IsNullOrEmpty(authToken))
                    webRequest.SetRequestHeader("Authorization", $"Bearer {authToken}");
                LoreMindHttp.ApplySecurityDefaults(webRequest);
                webRequest.timeout = _timeoutSeconds;

                (ConfigureRequest ?? DefaultConfigureRequest)?.Invoke(webRequest);
                return webRequest;
            }
            catch
            {
                webRequest.Dispose();
                throw;
            }
        }

        /// <summary>
        /// Gets the player token from <see cref="AuthTokenProvider"/> (or the default).
        /// Returns (true, null) when no provider is configured.
        /// </summary>
        internal async Task<(bool ok, string token, string error)> GetAuthTokenAsync()
        {
            var provider = AuthTokenProvider ?? DefaultAuthTokenProvider;
            if (provider == null)
                return (true, null, null);

            try
            {
                string token = await provider();
                if (string.IsNullOrWhiteSpace(token))
                    return (false, null, "The auth token provider returned no player session token.");
                return (true, token.Trim(), null);
            }
            catch (Exception ex)
            {
                return (false, null, $"Could not get the player session token: {ex.Message}");
            }
        }

        private async Task<LoreMindRequestPolicy.Attempt> SendOnceAsync(string jsonBody, CancellationToken cancellationToken)
        {
            var (ok, token, tokenError) = await GetAuthTokenAsync();
            if (!ok)
            {
                LoreMindLogger.LogError(LogCategory.Lore, $"[CustomBackendTransport] {tokenError}");
                return new LoreMindRequestPolicy.Attempt(0, CreateErrorResponse(LoreMindErrorCodes.AuthFailed, tokenError));
            }

            using (UnityWebRequest webRequest = CreateRequest(jsonBody, token))
            {
                var outcome = await LoreMindHttp.SendAsync(webRequest, LoreMindRequestPolicy.MaxResponseBytes, cancellationToken);

                if (outcome == LoreMindHttp.Outcome.Cancelled)
                    return new LoreMindRequestPolicy.Attempt(0, LoreMindRequestPolicy.CancelledResponse());

                long status = webRequest.responseCode;

                if (outcome == LoreMindHttp.Outcome.TooLarge)
                {
                    LoreMindLogger.LogError(LogCategory.Lore,
                        $"[CustomBackendTransport] Response larger than {LoreMindRequestPolicy.MaxResponseBytes} bytes; stopped reading it.");
                    return new LoreMindRequestPolicy.Attempt(status, CreateErrorResponse(
                        LoreMindErrorCodes.ResponseTooLarge, "The backend's response was too large."));
                }

                // Transport-level errors: the backend could not be reached
                if (webRequest.result == UnityWebRequest.Result.ConnectionError ||
                    webRequest.result == UnityWebRequest.Result.DataProcessingError)
                {
                    LoreMindLogger.LogError(LogCategory.Lore,
                        $"[CustomBackendTransport] Connection error: {webRequest.error}");
                    return new LoreMindRequestPolicy.Attempt(status,
                        CreateErrorResponse(LoreMindErrorCodes.ConnectionError, webRequest.error));
                }

                string responseText = webRequest.downloadHandler?.text;

                // HTTP errors: map by the forwarded status, keeping the backend's message
                if (webRequest.result != UnityWebRequest.Result.Success)
                {
                    var attempt = LoreMindHttpErrors.MapAttempt(
                        status, responseText, webRequest.GetResponseHeader("Retry-After"),
                        webRequest.error, DateTimeOffset.UtcNow, keepKnownCodes: true);

                    LoreMindHttpErrors.LogFailure("CustomBackendTransport", status, attempt.Response);
                    return attempt;
                }

                var response = ParseResponse(responseText);

                if (response == null)
                {
                    LoreMindLogger.LogError(LogCategory.Lore,
                        $"[CustomBackendTransport] Failed to parse response: {LoreMindHttpErrors.TruncateForLog(responseText)}");
                    return new LoreMindRequestPolicy.Attempt(status,
                        CreateErrorResponse(LoreMindErrorCodes.ParseError, "Failed to parse backend response"));
                }

                if (response.success)
                {
                    LoreMindLogger.LogDebug(LogCategory.Lore,
                        "[CustomBackendTransport] Response received successfully");
                    LoreMindServerWarnings.Log("CustomBackendTransport", response);
                }

                return new LoreMindRequestPolicy.Attempt(status, response);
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
                    $"[CustomBackendTransport] Failed to parse response: {ex.Message}");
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
