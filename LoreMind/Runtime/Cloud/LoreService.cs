using System;
using System.Threading;
using System.Threading.Tasks;
using Peek.LoreMind.Core;
using Peek.LoreMind.Cloud.Data;

namespace Peek.LoreMind.Cloud
{
    /// <summary>
    /// Legacy low-level service for the NPC interact API, kept so existing code
    /// compiles. New code should use <see cref="LoreMindNPC"/>, which honors the
    /// project's transport mode, or an <see cref="ILoreMindTransport"/> directly.
    ///
    /// LoreService authenticates with the Server API key, so it only works where that
    /// key may live: the Unity Editor (key from Control Panel) and Dedicated Server
    /// builds (<see cref="SetServerMediatedAuth"/>). In a game client build every call
    /// returns <see cref="LoreMindErrorCodes.ConfigError"/>; route NPC requests through
    /// your backend with <see cref="CustomBackendTransport"/> instead.
    /// </summary>
    [Obsolete("Use LoreMindNPC (which honors the project's transport mode) or an ILoreMindTransport. " +
              "LoreService needs the Server API key, which must never ship in a game client.")]
    public class LoreService
    {
        private const string ClientBuildMessage =
            "LoreService cannot call LoreMind from a game client: it needs the Server API key, " +
            "which must never ship in a client build. Use LoreMindNPC with the CustomBackend " +
            "transport mode, so your backend adds the key.";

        private readonly bool _isInitialized;

#if UNITY_EDITOR || UNITY_SERVER
        private readonly string _baseUrl;

        // Server API key and player, set from Editor settings or SetServerMediatedAuth (server builds)
        private string _serverApiKey;
        private string _playerId;
#endif

        /// <summary>
        /// Returns true if the service is ready for use.
        /// </summary>
        public bool IsReady => _isInitialized;

        /// <summary>
        /// The player ID sent with requests (always null in a game client build).
        /// </summary>
#if UNITY_EDITOR || UNITY_SERVER
        public string PlayerId => _playerId;
#else
        public string PlayerId => null;
#endif

        /// <summary>
        /// Creates a new LoreService for Lore Intelligence API calls.
        /// </summary>
        /// <param name="baseUrl">Base URL for the LoreMind API</param>
        public LoreService(string baseUrl)
        {
            if (baseUrl == null)
                throw new ArgumentNullException(nameof(baseUrl));
            if (string.IsNullOrWhiteSpace(baseUrl))
                throw new ArgumentException("Base URL cannot be null or empty", nameof(baseUrl));

#if UNITY_EDITOR || UNITY_SERVER
            _baseUrl = baseUrl.Trim().TrimEnd('/');
#endif

#if UNITY_EDITOR
            var settings = LoreMindProjectSettings.Instance;
            if (settings != null)
            {
                _serverApiKey = settings.ServerApiKey;
                _playerId = settings.TestPlayerId;
            }
#endif

            _isInitialized = true;

            LoreMindLogger.LogInitialization(LogCategory.Lore,
                "[LoreService] Lore Intelligence service initialized");
        }

#if UNITY_EDITOR || UNITY_SERVER
        /// <summary>
        /// Sets the player and Server API key. Available only in the Editor and in
        /// Dedicated Server builds (UNITY_SERVER): the Server API key must never be
        /// placed in a game client.
        /// </summary>
        /// <param name="playerId">Player's unique identifier</param>
        /// <param name="serverApiKey">Server API key (sk_server_*)</param>
        public void SetServerMediatedAuth(string playerId, string serverApiKey)
        {
            _playerId = playerId;
            _serverApiKey = serverApiKey?.Trim();
        }
#else
        /// <summary>
        /// Not available in game client builds: the Server API key must never ship in a game.
        /// </summary>
        [Obsolete(ServerKeyApiMessages.SetServerMediatedAuthUnavailable, true)]
        public void SetServerMediatedAuth(string playerId, string serverApiKey)
        {
        }
#endif

        /// <summary>
        /// Generate an NPC response using lore context.
        /// </summary>
        /// <param name="request">Request containing player text and Entity Mind ID</param>
        /// <returns>NPC response, or an error response; null only for a null or empty request</returns>
        public Task<NPCResponse> RespondAsync(NPCRespondRequest request)
        {
            return RespondAsync(request, CancellationToken.None);
        }

        /// <summary>
        /// <see cref="RespondAsync(NPCRespondRequest)"/> with cancellation.
        /// </summary>
        public Task<NPCResponse> RespondAsync(NPCRespondRequest request, CancellationToken cancellationToken)
        {
            if (!IsReady)
            {
                LoreMindLogger.LogError(LogCategory.Lore,
                    "[LoreService] Service not initialized");
                return Task.FromResult<NPCResponse>(null);
            }

            if (request == null || string.IsNullOrEmpty(request.text))
            {
                LoreMindLogger.LogWarning(LogCategory.Lore,
                    "[LoreService] RespondAsync called with null or empty request");
                return Task.FromResult<NPCResponse>(null);
            }

#if UNITY_EDITOR || UNITY_SERVER
            if (string.IsNullOrEmpty(_serverApiKey))
            {
#if UNITY_EDITOR
                LoreMindLogger.LogError(LogCategory.Lore,
                    "[LoreService] No Server API key. Set it in Window > LoreMind > Control Panel > Project tab.");
#else
                LoreMindLogger.LogError(LogCategory.Lore,
                    "[LoreService] No Server API key. Call SetServerMediatedAuth() on the dedicated server.");
#endif
                return Task.FromResult(CreateErrorResponse(LoreMindErrorCodes.ConfigError, "Server API key not configured"));
            }

            if (string.IsNullOrEmpty(_playerId))
            {
                LoreMindLogger.LogError(LogCategory.Lore,
                    "[LoreService] A player ID is required.");
                return Task.FromResult(CreateErrorResponse(LoreMindErrorCodes.ConfigError, "Player ID not set"));
            }

            DirectApiTransport transport;
            try
            {
                transport = new DirectApiTransport(_baseUrl, _serverApiKey, _playerId);
            }
            catch (ArgumentException ex)
            {
                // The base URL is not allowed (not https): the key is never sent to it
                LoreMindLogger.LogError(LogCategory.Lore, $"[LoreService] {ex.Message}");
                return Task.FromResult(CreateErrorResponse(LoreMindErrorCodes.ConfigError, ex.Message));
            }
            return transport.SendRequestAsync(request, cancellationToken);
#else
            LoreMindLogger.LogError(LogCategory.Lore, "[LoreService] " + ClientBuildMessage);
            return Task.FromResult(CreateErrorResponse(LoreMindErrorCodes.ConfigError, ClientBuildMessage));
#endif
        }

        private static NPCResponse CreateErrorResponse(string error, string message)
        {
            return new NPCResponse
            {
                success = false,
                error = error,
                message = message
            };
        }
    }
}
