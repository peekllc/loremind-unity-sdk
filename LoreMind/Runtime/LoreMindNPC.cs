using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Events;
using Peek.LoreMind.Core;
using Peek.LoreMind.Cloud;
using Peek.LoreMind.Cloud.Data;
using Peek.LoreMind.Context;

namespace Peek.LoreMind
{
    /// <summary>
    /// Core NPC component for LoreMind AI responses.
    /// Works with text input - no voice dependencies required.
    ///
    /// Usage:
    /// 1. Add this component to any GameObject representing an NPC
    /// 2. Set the Entity Mind ID (from your LoreMind dashboard)
    /// 3. Configure situational context (location, weather, NPC mood, etc.)
    /// 4. Call RespondAsync("player text") or Respond("player text")
    /// 5. Handle responses via events or the returned NPCResponse
    ///
    /// Conversation history is tracked locally and sent with each request.
    /// Call ClearConversationHistory() when starting a new conversation.
    /// </summary>
    [AddComponentMenu("LoreMind/LoreMind NPC")]
    [HelpURL("https://loremind.peekgames.dev/docs/unity-sdk/loremind-npc")]
    public class LoreMindNPC : MonoBehaviour, IContextSenseReceiver, ILocationZoneReceiver
    {
        #region Inspector Fields

        [Header("Entity Mind")]
        [Tooltip("Entity Mind ID from your LoreMind dashboard. Use the dropdown in the custom editor to select.")]
        [SerializeField]
        private string _entityMindId = "";

        [Header("Situational Context")]
        [Tooltip("Runtime context from your game world - location, weather, NPC mood, player state, etc.")]
        [SerializeField]
        private RuntimeContext _context = new RuntimeContext();

        [Header("Events")]
        [Tooltip("Fired once when the NPC replies successfully (reply text only)")]
        [SerializeField]
        private UnityEvent<string> _onResponseReceived = new UnityEvent<string>();

        [Tooltip("Fired once when the NPC replies successfully, with the full response (after On Response)")]
        [SerializeField]
        private UnityEvent<NPCResponse> _onResponseComplete = new UnityEvent<NPCResponse>();

        [Tooltip("Fired once when a request fails (human-readable message). OnRequestFinished fires right after with the error code.")]
        [SerializeField]
        private UnityEvent<string> _onError = new UnityEvent<string>();

        [Tooltip("Fired once when a request ends, success or failure, after the events above. Check NPCResponse.success; on failure NPCResponse.error holds a LoreMindErrorCodes code (RATE_LIMITED, LORE_UNAVAILABLE, ...) and retryAfter when the server set one. Not fired for BUSY.")]
        [SerializeField]
        private UnityEvent<NPCResponse> _onRequestFinished = new UnityEvent<NPCResponse>();

        [Header("Context Awareness")]
        [Tooltip("Automatically detect nearby characters and objects via trigger collider")]
        [SerializeField]
        private bool _autoSenseNearby = false;

        [Tooltip("Subscribe to global context (time, weather, world events)")]
        [SerializeField]
        private bool _syncGlobalContext = false;

        [Header("Sensing Settings")]
        [Tooltip("Radius for detecting nearby entities with ContextTag components")]
        [SerializeField]
        [Min(1f)]
        private float _senseRadius = 10f;

        [Tooltip("Layers to include in proximity sensing")]
        [SerializeField]
        private LayerMask _senseLayers = -1; // Everything by default

        [Tooltip("Maximum number of recent events to include in context")]
        [SerializeField]
        [Range(1, 50)]
        private int _maxRecentEvents = 10;

        [Tooltip("Maximum number of nearby entities to include in context")]
        [SerializeField]
        [Range(1, 100)]
        private int _maxNearbyEntities = 20;

        [Header("Long-Term Memory (Server Mediated Only)")]
        [Tooltip("Retrieve past memories about this player before responding. Requires Server Mediated mode with playerId.")]
        [SerializeField]
        private bool _enableMemoryRetrieval = false;

        [Header("Knowledge Gating")]
        [Tooltip("Optional subset of the Entity Mind's knowledge tags. Narrows which lore the NPC uses per request. Leave empty to use all tags. Unknown tags are ignored (a Console warning); if none exist on the Entity Mind, requests fail with UNKNOWN_KNOWLEDGE_TAGS. Blank entries are refused.")]
        [SerializeField]
        private string[] _activeKnowledgeTags;

        #endregion

        #region Public Properties

        /// <summary>
        /// Entity Mind ID from your LoreMind dashboard.
        /// </summary>
        public string EntityMindId
        {
            get => _entityMindId;
            set => _entityMindId = value;
        }

        /// <summary>
        /// Runtime situational context. Update this to reflect game state.
        /// </summary>
        public RuntimeContext Context
        {
            get => _context;
            set => _context = value ?? new RuntimeContext();
        }

        /// <summary>
        /// Fired once when the NPC replies successfully, with the reply text.
        /// </summary>
        public UnityEvent<string> OnResponseReceived => _onResponseReceived;

        /// <summary>
        /// Fired once when the NPC replies successfully, with the full
        /// <see cref="NPCResponse"/>, right after <see cref="OnResponseReceived"/>.
        /// Use <see cref="OnRequestFinished"/> to react to every request, success or failure.
        /// </summary>
        public UnityEvent<NPCResponse> OnResponseComplete => _onResponseComplete;

        /// <summary>
        /// Fired once when a request fails, with a human-readable message.
        /// <see cref="OnRequestFinished"/> fires right after with the error code.
        /// </summary>
        public UnityEvent<string> OnError => _onError;

        /// <summary>
        /// Fired once when a request ends, success or failure, after
        /// <see cref="OnResponseComplete"/> or <see cref="OnError"/>: the place to hide a
        /// "thinking" indicator. On failure <see cref="NPCResponse.error"/> holds a
        /// <see cref="LoreMindErrorCodes"/> code and <see cref="NPCResponse.retryAfter"/>
        /// the server's requested wait, if any. Not fired for a call refused with
        /// <see cref="LoreMindErrorCodes.Busy"/>, so it never ends the wait for the
        /// request still running.
        /// </summary>
        public UnityEvent<NPCResponse> OnRequestFinished => _onRequestFinished;

        /// <summary>
        /// Is a response currently being generated?
        /// </summary>
        public bool IsProcessing { get; private set; }

        /// <summary>
        /// Last response text received from the NPC.
        /// </summary>
        public string LastResponse { get; private set; }

        /// <summary>
        /// Last full response data including metadata.
        /// </summary>
        public NPCResponse LastResponseData { get; private set; }

        /// <summary>
        /// Whether auto-sensing of nearby entities is enabled.
        /// </summary>
        public bool AutoSenseNearby
        {
            get => _autoSenseNearby;
            set
            {
                if (_autoSenseNearby != value)
                {
                    _autoSenseNearby = value;
                    if (Application.isPlaying)
                    {
                        if (value) SetupSenseCollider();
                        else CleanupSenseCollider();
                    }
                }
            }
        }

        /// <summary>
        /// Whether to sync with GlobalContextManager.
        /// </summary>
        public bool SyncGlobalContext
        {
            get => _syncGlobalContext;
            set => _syncGlobalContext = value;
        }

        /// <summary>
        /// Radius for proximity sensing.
        /// </summary>
        public float SenseRadius
        {
            get => _senseRadius;
            set
            {
                _senseRadius = Mathf.Max(1f, value);
                UpdateSenseColliderRadius();
            }
        }

        /// <summary>
        /// Layer mask for sensing.
        /// </summary>
        public LayerMask SenseLayers
        {
            get => _senseLayers;
            set => _senseLayers = value;
        }

        /// <summary>
        /// Current location zone the NPC is in (if any).
        /// </summary>
        public LocationZone CurrentLocationZone => _currentLocationZone;

        /// <summary>
        /// Read-only access to currently detected nearby entities.
        /// </summary>
        public IReadOnlyCollection<ContextTag> NearbyEntities => _nearbyEntities;

        /// <summary>
        /// Enable memory retrieval - NPC will remember past interactions with this player.
        /// Requires Server Mediated mode.
        /// </summary>
        public bool EnableMemoryRetrieval
        {
            get => _enableMemoryRetrieval;
            set => _enableMemoryRetrieval = value;
        }

        /// <summary>
        /// Optional token, signed by your game's server for this player, sent with every
        /// request as <see cref="NPCRespondRequest.playerAssertion"/> while it is set.
        /// When your project requires signed players, memory requests need it (see
        /// <see cref="LoreMindErrorCodes.PlayerAssertionRequired"/> and
        /// <see cref="LoreMindErrorCodes.PlayerAssertionInvalid"/>).
        ///
        /// Only your server signs tokens, with your project's player signing secret.
        /// Never put the signing secret in a game build.
        ///
        /// The NPC keeps sending the same token until you change this property. A token is
        /// valid for at most 1 hour, so replace it with a fresh one from your server
        /// before it expires: for example, get a new one for each conversation, or when a
        /// request fails with <see cref="LoreMindErrorCodes.PlayerAssertionInvalid"/>.
        /// The token is kept in memory only, never saved with the scene. Null (the
        /// default) sends none.
        /// <code>
        /// // The token comes from your game's backend, which signed it for this player
        /// npc.PlayerAssertion = await myBackend.GetLoreMindPlayerTokenAsync();
        /// var response = await npc.RespondAsync(playerText);
        /// </code>
        /// See https://loremind.peekgames.dev/docs/api/signed-players
        /// </summary>
        public string PlayerAssertion { get; set; }

        /// <summary>
        /// Optional subset of the Entity Mind's knowledge tags to use for requests.
        /// Narrows which lore the NPC uses; it can only restrict, never expand access.
        /// Set at runtime to gate knowledge based on quest progression.
        /// If null or empty, the Entity Mind's full tags are used. Tags the Entity Mind
        /// does not have are ignored (logged as a warning in the Editor and Development
        /// Builds); if none of them exist, the request fails with
        /// <see cref="LoreMindErrorCodes.UnknownKnowledgeTags"/>. A null, empty or
        /// whitespace tag is a <see cref="LoreMindErrorCodes.ValidationError"/>.
        /// </summary>
        public string[] ActiveKnowledgeTags
        {
            get => _activeKnowledgeTags;
            set => _activeKnowledgeTags = value;
        }

        #endregion

        #region Private Fields

        private ILoreMindTransport _transport;
        private bool _transportInitialized;
        internal readonly List<ConversationMessage> _conversationHistory = new List<ConversationMessage>();

        // Context sensing
        private HashSet<ContextTag> _nearbyEntities = new HashSet<ContextTag>();
        private GameObject _senseAreaObject;
        private LocationZone _currentLocationZone;

        #endregion

        #region Public Methods

        /// <summary>
        /// Generate a response to player input (async).
        /// Conversation history is tracked and sent automatically.
        ///
        /// Every call ends in exactly one outcome and never returns null:
        /// <list type="bullet">
        /// <item>Success: <see cref="NPCResponse.success"/> is true; <see cref="OnResponseReceived"/>,
        /// <see cref="OnResponseComplete"/> then <see cref="OnRequestFinished"/> fire once each.</item>
        /// <item>Failure: <see cref="NPCResponse.success"/> is false, <see cref="NPCResponse.error"/>
        /// holds a <see cref="LoreMindErrorCodes"/> code (for example CONFIG_ERROR, RATE_LIMITED,
        /// LORE_UNAVAILABLE) and <see cref="NPCResponse.response"/> is empty;
        /// <see cref="OnError"/> then <see cref="OnRequestFinished"/> fire once each.</item>
        /// <item>Empty player text: an EMPTY_TEXT response; only <see cref="OnRequestFinished"/> fires.</item>
        /// <item>Called while the NPC is still answering: a BUSY response and no event, so the
        /// request still running is not affected.</item>
        /// <item>NPC destroyed while waiting: the request is stopped and a CANCELLED response is
        /// returned without firing any event.</item>
        /// </list>
        /// An error never carries substitute dialogue.
        /// </summary>
        /// <param name="playerText">Text input from the player</param>
        /// <returns>The NPC response, or an error response (never null)</returns>
        public Task<NPCResponse> RespondAsync(string playerText)
        {
            return RespondAsync(playerText, CancellationToken.None);
        }

        /// <summary>
        /// <see cref="RespondAsync(string)"/> with cancellation. The request also stops on
        /// its own when this NPC is destroyed or the application quits.
        /// </summary>
        /// <param name="playerText">Text input from the player</param>
        /// <param name="cancellationToken">Cancels the request; the result is then a CANCELLED error response</param>
        public async Task<NPCResponse> RespondAsync(string playerText, CancellationToken cancellationToken)
        {
            // Called on an NPC that is already destroyed (a stale reference): reading
            // `name` would throw MissingReferenceException. Same outcome as being
            // destroyed while waiting: CANCELLED, no events.
            // https://docs.unity3d.com/ScriptReference/Object-operator_Object.html
            if (this == null)
                return ErrorResponse(LoreMindErrorCodes.Cancelled, "The NPC was destroyed.");

            // Captured up front: after an await this object may have been destroyed.
            string npcName = name;

            if (string.IsNullOrEmpty(playerText))
            {
                LoreMindLogger.LogWarning(LogCategory.Lore,
                    $"[LoreMindNPC:{npcName}] RespondAsync called with empty text");
                var empty = ErrorResponse(LoreMindErrorCodes.EmptyText, "Player text is empty.");
                SafeInvoke(_onRequestFinished, empty);
                return empty;
            }

            if (IsProcessing)
            {
                LoreMindLogger.LogWarning(LogCategory.Lore,
                    $"[LoreMindNPC:{npcName}] Already processing a request");
                // No event: OnRequestFinished belongs to the request still running
                return ErrorResponse(LoreMindErrorCodes.Busy,
                    "This NPC is still answering the previous message. Wait for OnRequestFinished before sending another.");
            }

            if (!EnsureServiceInitialized())
            {
                return Fail(LoreMindErrorCodes.ConfigError,
                    "LoreMind transport not available. Check configuration in Window > LoreMind > Control Panel.");
            }

            var request = BuildRequest(playerText);
            if (request == null)
            {
                return Fail(LoreMindErrorCodes.ConfigError,
                    "Entity Mind ID is required. Select an Entity Mind in the inspector.");
            }

            string requestError = NpcRequestSerializer.ValidateRequest(request);
            if (requestError != null)
            {
                LoreMindLogger.LogError(LogCategory.Lore, $"[LoreMindNPC:{npcName}] {requestError}");
                return Fail(LoreMindErrorCodes.ValidationError, requestError);
            }

            LoreMindLogger.LogDebug(LogCategory.Lore,
                $"[LoreMindNPC:{npcName}] Sending: '{LoreMindLogger.Content(TruncateForLog(playerText, 50))}'");

            IsProcessing = true;
            NPCResponse response;

            try
            {
                using (var linked = CreateRequestTokenSource(cancellationToken))
                {
                    response = await _transport.SendRequestAsync(request, linked.Token);
                }
            }
            catch (Exception ex)
            {
                LoreMindLogger.LogError(LogCategory.Lore,
                    $"[LoreMindNPC:{npcName}] Transport threw: {ex.Message}");
                response = ErrorResponse(LoreMindErrorCodes.TransportError, ex.Message);
            }
            finally
            {
                IsProcessing = false;
            }

            if (response == null)
                response = ErrorResponse(LoreMindErrorCodes.TransportError, "The transport returned no response.");

            // Destroyed while waiting: touch nothing on the dead object, fire no events and
            // report CANCELLED, as documented. In Play mode destroyCancellationToken already
            // stops the request; in Edit mode it is not used, so a reply that still arrived
            // is discarded here too.
            if (this == null)
                return ErrorResponse(LoreMindErrorCodes.Cancelled, "The NPC was destroyed.");

            LastResponseData = response;

            if (response.success)
            {
                LastResponse = response.response;
                RecordExchange(playerText, response);

                LoreMindLogger.LogDebug(LogCategory.Lore,
                    $"[LoreMindNPC:{npcName}] Response: '{LoreMindLogger.Content(response.response)}' (history: {_conversationHistory.Count} msgs)");

                SafeInvoke(_onResponseReceived, response.response);
                SafeInvoke(_onResponseComplete, response);
            }
            else
            {
                LoreMindLogger.LogWarning(LogCategory.Lore,
                    $"[LoreMindNPC:{npcName}] Request failed ({response.error}): {response.message}");

                SafeInvoke(_onError, ErrorText(response));
            }

            SafeInvoke(_onRequestFinished, response);
            return response;
        }

        /// <summary>
        /// Fire-and-forget version that triggers events.
        /// Use this for simple integration where you just wire up events in the inspector.
        /// </summary>
        /// <param name="playerText">Text input from the player</param>
        public async void Respond(string playerText)
        {
            // RespondAsync never throws for request failures (they arrive through OnError),
            // and listener exceptions are logged, so nothing escapes this async void.
            await RespondAsync(playerText);
        }

        /// <summary>
        /// Clear conversation history to start a fresh conversation.
        /// Call this when the player walks away and returns, or to reset the conversation.
        /// </summary>
        public void ClearConversationHistory()
        {
            _conversationHistory.Clear();
            LoreMindLogger.LogDebug(LogCategory.Lore,
                $"[LoreMindNPC:{name}] Conversation history cleared");
        }

        /// <summary>
        /// Add a message to the conversation history.
        /// Use this to seed history with scripted dialogue (e.g., intro lines)
        /// so the NPC has context for the player's first response.
        /// Only the most recent 50 messages are kept (the server accepts no more).
        /// </summary>
        /// <param name="message">A ConversationMessage created via ConversationMessage.User() or ConversationMessage.Assistant()</param>
        public void AddToConversationHistory(ConversationMessage message)
        {
            if (message == null) return;
            _conversationHistory.Add(message);
            TrimConversationHistory(MaxConversationMessages);
        }

        /// <summary>
        /// Get the current conversation history length.
        /// </summary>
        public int ConversationHistoryCount => _conversationHistory.Count;

        /// <summary>
        /// Override the transport used by this NPC.
        /// Use for testing, fallbacks, or custom backend integrations.
        /// Pass null to revert to settings-based transport.
        /// </summary>
        /// <param name="transport">Custom transport implementation, or null to use default</param>
        public void SetTransport(ILoreMindTransport transport)
        {
            if (transport == null)
            {
                // Revert to settings-based transport
                _transport = LoreMindProjectSettings.Instance?.CreateTransport();
                _transportInitialized = _transport != null;
            }
            else
            {
                _transport = transport;
                _transportInitialized = true;
            }
        }

        /// <summary>
        /// Get the current transport instance.
        /// Useful for subscribing to transport events (OnRequestSending, OnResponseReceived, OnTransportError).
        /// </summary>
        public ILoreMindTransport Transport
        {
            get
            {
                EnsureServiceInitialized();
                return _transport;
            }
        }

        /// <summary>
        /// Maximum number of conversation messages to send with each request.
        /// The backend rejects requests with more than 50 messages.
        /// </summary>
        private const int MaxConversationMessages = 50;

        /// <summary>
        /// Number of recent messages to keep after a memory checkpoint.
        /// When earlier turns were moved to long-term memory (memoryCheckpoint=true), older
        /// messages are trimmed. Keeps the 4 most recent messages
        /// (2 user + 2 assistant exchanges) for immediate conversation context.
        /// </summary>
        private const int MessagesToKeepAfterCheckpoint = 4;

        /// <summary>
        /// Adds a successful exchange to the history and trims it: to the last few
        /// messages after a memory checkpoint (long-term memory fills the gap), and
        /// never beyond what the server accepts.
        /// </summary>
        private void RecordExchange(string playerText, NPCResponse response)
        {
            _conversationHistory.Add(ConversationMessage.User(playerText));
            _conversationHistory.Add(ConversationMessage.Assistant(response.response));

            if (response.metadata?.memoryCheckpoint == true)
            {
                TrimConversationHistory(MessagesToKeepAfterCheckpoint);
                LoreMindLogger.LogDebug(LogCategory.Lore,
                    $"[LoreMindNPC:{name}] Memory checkpoint reached - trimmed conversation history to {_conversationHistory.Count} msgs");
            }
            else
            {
                TrimConversationHistory(MaxConversationMessages);
            }
        }

        /// <summary>
        /// Keeps only the most recent <paramref name="keep"/> messages.
        /// </summary>
        private void TrimConversationHistory(int keep)
        {
            if (_conversationHistory.Count <= keep)
                return;

            _conversationHistory.RemoveRange(0, _conversationHistory.Count - keep);
        }

        private NPCResponse Fail(string code, string message)
        {
            var response = ErrorResponse(code, message);
            SafeInvoke(_onError, message);
            SafeInvoke(_onRequestFinished, response);
            return response;
        }

        private static NPCResponse ErrorResponse(string code, string message)
        {
            return new NPCResponse { success = false, error = code, message = message };
        }

        private static string ErrorText(NPCResponse response)
        {
            if (!string.IsNullOrEmpty(response.message)) return response.message;
            if (!string.IsNullOrEmpty(response.error)) return response.error;
            return "Unknown error";
        }

        /// <summary>
        /// Invokes a UnityEvent so that an exception in a listener is logged instead of
        /// escaping into the request flow (where it would turn a success into an error
        /// or fire events twice).
        /// </summary>
        private void SafeInvoke<T>(UnityEvent<T> unityEvent, T argument)
        {
            if (unityEvent == null) return;
            try
            {
                unityEvent.Invoke(argument);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex, this);
            }
        }

        /// <summary>
        /// The token for one request: the caller's, plus (in Play mode) this NPC's
        /// destruction and the application quitting. In Edit mode a destroyed NPC is
        /// detected after the request instead.
        /// https://docs.unity3d.com/ScriptReference/MonoBehaviour-destroyCancellationToken.html
        /// https://docs.unity3d.com/ScriptReference/Application-exitCancellationToken.html
        /// </summary>
        private CancellationTokenSource CreateRequestTokenSource(CancellationToken callerToken)
        {
            if (!Application.isPlaying)
                return CancellationTokenSource.CreateLinkedTokenSource(callerToken);

            return CancellationTokenSource.CreateLinkedTokenSource(
                callerToken, destroyCancellationToken, Application.exitCancellationToken);
        }

        /// <summary>
        /// Update a specific context field at runtime.
        /// For bulk updates, modify the Context property directly.
        /// </summary>
        public void SetContextField(string field, string value)
        {
            switch (field.ToLowerInvariant())
            {
                case "location": _context.location = value; break;
                case "locationdetails": _context.locationDetails = value; break;
                case "timeofday": _context.timeOfDay = value; break;
                case "weather": _context.weather = value; break;
                case "atmosphere": _context.atmosphere = value; break;
                case "situation": _context.situation = value; break;
                case "npcmood": _context.npcMood = value; break;
                case "npcactivity": _context.npcActivity = value; break;
                case "playerappearance": _context.playerAppearance = value; break;
                case "playerreputation": _context.playerReputation = value; break;
                case "custom": _context.custom = value; break;
                default:
                    LoreMindLogger.LogWarning(LogCategory.Lore,
                        $"[LoreMindNPC:{gameObject.name}] Unknown context field: {field}");
                    break;
            }
        }

        /// <summary>
        /// Set the NPC's location context.
        /// </summary>
        /// <param name="location">Location name (e.g., "The Rusty Tavern")</param>
        /// <param name="details">Optional details (e.g., "Crowded and noisy")</param>
        public void SetLocation(string location, string details = null)
        {
            _context.location = location;
            if (details != null)
                _context.locationDetails = details;
        }

        /// <summary>
        /// Set a custom context key-value pair.
        /// </summary>
        public void SetCustomContext(string key, string value)
        {
            _context.SetCustom(key, value);
        }

        /// <summary>
        /// Get a custom context value by key.
        /// </summary>
        public string GetCustomContext(string key)
        {
            return _context.GetCustom(key);
        }

        /// <summary>
        /// Remove a custom context entry.
        /// </summary>
        public void RemoveCustomContext(string key)
        {
            _context.RemoveCustom(key);
        }

        #endregion

        #region Unity Lifecycle

        private void OnEnable()
        {
            if (_autoSenseNearby)
            {
                SetupSenseCollider();
            }

        }

        private void OnDisable()
        {
            CleanupSenseCollider();
            _nearbyEntities.Clear();
        }

        #endregion

        #region IContextSenseReceiver Implementation

        /// <summary>
        /// Called when a ContextTag-marked entity enters the sense area.
        /// </summary>
        void IContextSenseReceiver.OnContextEntityEntered(ContextTag entity)
        {
            if (entity != null)
            {
                _nearbyEntities.Add(entity);
                LoreMindLogger.LogDebug(LogCategory.Lore,
                    $"[LoreMindNPC:{gameObject.name}] Sensed: {entity.DisplayName}");
            }
        }

        /// <summary>
        /// Called when a ContextTag-marked entity exits the sense area.
        /// </summary>
        void IContextSenseReceiver.OnContextEntityExited(ContextTag entity)
        {
            if (entity != null)
            {
                _nearbyEntities.Remove(entity);
                LoreMindLogger.LogDebug(LogCategory.Lore,
                    $"[LoreMindNPC:{gameObject.name}] Lost sight of: {entity.DisplayName}");
            }
        }

        #endregion

        #region ILocationZoneReceiver Implementation

        /// <summary>
        /// Called when entering a location zone.
        /// </summary>
        void ILocationZoneReceiver.OnEnteredLocationZone(LocationZone zone)
        {
            if (zone == null) return;

            // Check priority if already in a zone
            if (_currentLocationZone != null && zone.Priority <= _currentLocationZone.Priority)
                return;

            _currentLocationZone = zone;

            // Update location context
            if (!string.IsNullOrEmpty(zone.LocationName))
                _context.location = zone.LocationName;
            if (!string.IsNullOrEmpty(zone.LocationDetails))
                _context.locationDetails = zone.LocationDetails;

            // Weather and atmosphere are LOCAL to zones (not global)
            if (!string.IsNullOrEmpty(zone.Weather))
                _context.weather = zone.Weather;
            if (!string.IsNullOrEmpty(zone.Atmosphere))
                _context.atmosphere = zone.Atmosphere;

            // Apply custom context from zone
            foreach (var entry in zone.CustomContext)
            {
                if (!string.IsNullOrEmpty(entry.key))
                    _context.SetCustom(entry.key, entry.value);
            }

            LoreMindLogger.LogDebug(LogCategory.Lore,
                $"[LoreMindNPC:{gameObject.name}] Entered location: {zone.LocationName}");
        }

        /// <summary>
        /// Called when exiting a location zone.
        /// </summary>
        void ILocationZoneReceiver.OnExitedLocationZone(LocationZone zone)
        {
            if (zone == null || _currentLocationZone != zone) return;

            // Clear location context
            _context.location = "";
            _context.locationDetails = "";
            _currentLocationZone = null;

            // Clear weather/atmosphere if they were set by this zone
            if (!string.IsNullOrEmpty(zone.Weather))
                _context.weather = "";
            if (!string.IsNullOrEmpty(zone.Atmosphere))
                _context.atmosphere = "";

            // Remove custom context that was set by the zone
            foreach (var entry in zone.CustomContext)
            {
                if (!string.IsNullOrEmpty(entry.key))
                    _context.RemoveCustom(entry.key);
            }

            LoreMindLogger.LogDebug(LogCategory.Lore,
                $"[LoreMindNPC:{gameObject.name}] Exited location: {zone.LocationName}");
        }

        #endregion

        #region Context Sensing

        private void SetupSenseCollider()
        {
            if (_senseAreaObject != null) return;

            // Create child object for sense area
            _senseAreaObject = new GameObject("SenseArea");
            _senseAreaObject.transform.SetParent(transform, false);
            _senseAreaObject.layer = gameObject.layer;

            // Add trigger collider
            var collider = _senseAreaObject.AddComponent<SphereCollider>();
            collider.isTrigger = true;
            collider.radius = _senseRadius;

            // Add Rigidbody for trigger events (kinematic, no gravity)
            var rb = _senseAreaObject.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            // Add listener
            var listener = _senseAreaObject.AddComponent<SenseAreaListener>();
            listener.Initialize(this, _senseLayers);

            LoreMindLogger.LogDebug(LogCategory.Lore,
                $"[LoreMindNPC:{gameObject.name}] Sense area created (radius: {_senseRadius}m)");
        }

        private void CleanupSenseCollider()
        {
            if (_senseAreaObject != null)
            {
                if (Application.isPlaying)
                    Destroy(_senseAreaObject);
                else
                    DestroyImmediate(_senseAreaObject);

                _senseAreaObject = null;
            }
        }

        private void UpdateSenseColliderRadius()
        {
            if (_senseAreaObject != null)
            {
                var collider = _senseAreaObject.GetComponent<SphereCollider>();
                if (collider != null)
                    collider.radius = _senseRadius;
            }
        }

        /// <summary>
        /// Builds the context for one request from every source (the NPC's own context,
        /// global context, entities sensed right now, and an INpcContextProvider) without
        /// modifying the NPC's own <see cref="Context"/>.
        /// </summary>
        internal RuntimeContext GatherContext()
        {
            GlobalContextManager global = _syncGlobalContext ? GlobalContextManager.Instance : null;

            List<string> characters = null;
            List<string> objects = null;
            if (_autoSenseNearby)
            {
                characters = new List<string>();
                objects = new List<string>();
                int totalCount = 0;

                // Closest first; entities destroyed since they were sensed are skipped
                var sortedEntities = _nearbyEntities
                    .Where(e => e != null)
                    .OrderBy(e => Vector3.SqrMagnitude(e.transform.position - transform.position));

                foreach (var entity in sortedEntities)
                {
                    if (totalCount >= _maxNearbyEntities) break;

                    string displayText = entity.GetDisplayText(transform.position);
                    if (entity.IsCharacter)
                        characters.Add(displayText);
                    else
                        objects.Add(displayText);

                    totalCount++;
                }
            }

            NpcContextData provided = GetComponent<INpcContextProvider>()?.GetCurrentContext();

            return RuntimeContextMerger.Merge(
                _context, global, characters, objects, provided, _maxRecentEvents, _maxNearbyEntities);
        }

        #endregion

        #region Private Methods

        private bool EnsureServiceInitialized()
        {
            if (_transportInitialized && _transport != null)
                return true;

            var settings = LoreMindProjectSettings.Instance;
            if (settings == null)
            {
                LoreMindLogger.LogError(LogCategory.Lore,
                    "[LoreMindNPC] LoreMindProjectSettings not found");
                return false;
            }

            try
            {
                _transport = settings.CreateTransport();

                if (_transport == null)
                {
                    LoreMindLogger.LogError(LogCategory.Lore,
                        "[LoreMindNPC] Failed to create transport. Check your transport configuration.");
                    return false;
                }

                _transportInitialized = true;
                return true;
            }
            catch (Exception ex)
            {
                LoreMindLogger.LogError(LogCategory.Lore,
                    $"[LoreMindNPC] Failed to initialize transport: {ex.Message}");
                return false;
            }
        }

        internal NPCRespondRequest BuildRequest(string playerText)
        {
            if (string.IsNullOrWhiteSpace(_entityMindId))
            {
                LoreMindLogger.LogError(LogCategory.Lore,
                    $"[LoreMindNPC:{name}] Entity Mind ID is required. Select an Entity Mind in the inspector.");
                return null;
            }

            // Fresh, current awareness for this request (the NPC's own context is not modified)
            RuntimeContext context = GatherContext();

            var request = new NPCRespondRequest
            {
                text = playerText,
                entityMindId = _entityMindId,
                context = context.HasAnyContext() ? context : null,
                conversationHistory = _conversationHistory.Count > 0
                    ? (_conversationHistory.Count > MaxConversationMessages
                        ? _conversationHistory.Skip(_conversationHistory.Count - MaxConversationMessages).ToArray()
                        : _conversationHistory.ToArray())
                    : null
            };

            // Add memory options if enabled (requires Server Mediated mode)
            if (_enableMemoryRetrieval)
            {
                request.memory = new MemoryOptions
                {
                    retrieve = true
                };
            }

            // Knowledge gating: narrows which lore this request may search
            if (_activeKnowledgeTags != null && _activeKnowledgeTags.Length > 0)
            {
                request.activeKnowledgeTags = (string[])_activeKnowledgeTags.Clone();
            }

            // Signed players: the token the game's server signed for this player
            if (!string.IsNullOrEmpty(PlayerAssertion))
            {
                request.playerAssertion = PlayerAssertion;
            }

            if (request.context != null)
            {
                LoreMindLogger.LogDebug(LogCategory.Lore,
                    $"[LoreMindNPC:{name}] Context: location={context.location}, mood={context.npcMood}, weather={context.weather}");
            }

            return request;
        }

        private string TruncateForLog(string text, int maxLength)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= maxLength)
                return text ?? "";

            return text.Substring(0, maxLength) + "...";
        }

        #endregion
    }

}
