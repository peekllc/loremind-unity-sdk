using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Events;
using Peek.LoreMind.Core;
using Peek.LoreMind.Cloud.Data;

namespace Peek.LoreMind.Cloud
{
    /// <summary>
    /// Legacy NPC component, kept so existing scenes and code keep working.
    /// Use <see cref="LoreMindNPC"/> for new NPCs: it adds conversation history,
    /// situational context, memory and knowledge gating.
    ///
    /// EntityMind sends requests through the project's configured transport
    /// (EditorDirect in the Editor, CustomBackend in builds), like LoreMindNPC.
    /// </summary>
    [Obsolete("Use LoreMindNPC. EntityMind is kept only so existing scenes keep working.")]
    [AddComponentMenu("")] // Hidden from Add Component: new NPCs should use LoreMindNPC
    public class EntityMind : MonoBehaviour
    {
        #region Inspector Fields

        [Header("Cloud Entity Mind")]
        [Tooltip("Entity Mind ID from dashboard - select using the dropdown in the custom editor")]
        public string entityMindId = "";

        [Header("Events")]
        [Tooltip("Fired once when a reply arrives (reply text only)")]
        [SerializeField]
        private UnityEvent<string> _onResponseReceived = new UnityEvent<string>();

        [Tooltip("Fired once when a reply arrives (full response with metadata)")]
        [SerializeField]
        private UnityEvent<NPCResponse> _onResponseReceivedAdvanced = new UnityEvent<NPCResponse>();

        [Tooltip("Fired once when a request fails")]
        [SerializeField]
        private UnityEvent<string> _onError = new UnityEvent<string>();

        #endregion

        #region Public Properties

        /// <summary>
        /// Event fired when response is received (simple string).
        /// </summary>
        public UnityEvent<string> OnResponseReceived => _onResponseReceived;

        /// <summary>
        /// Event fired when response is received (full response with metadata).
        /// </summary>
        public UnityEvent<NPCResponse> OnResponseReceivedAdvanced => _onResponseReceivedAdvanced;

        /// <summary>
        /// Event fired when an error occurs.
        /// </summary>
        public UnityEvent<string> OnError => _onError;

        /// <summary>
        /// Is a response currently being generated?
        /// </summary>
        public bool IsProcessing { get; private set; }

        /// <summary>
        /// Last response received from the service.
        /// </summary>
        public NPCResponse LastResponse { get; private set; }

        #endregion

        #region Private Fields

        private ILoreMindTransport _transport;

        #endregion

        #region Public Methods

        /// <summary>
        /// Generate a response to player input (async).
        /// </summary>
        /// <param name="playerText">Text input from the player</param>
        /// <returns>The response or an error response; null when the request could not be made at all</returns>
        public async Task<NPCResponse> RespondAsync(string playerText)
        {
            string npcName = name;

            if (string.IsNullOrEmpty(playerText))
            {
                LoreMindLogger.LogWarning(LogCategory.Lore,
                    $"[EntityMind:{npcName}] RespondAsync called with empty text");
                return null;
            }

            if (IsProcessing)
            {
                LoreMindLogger.LogWarning(LogCategory.Lore,
                    $"[EntityMind:{npcName}] Already processing a request");
                return null;
            }

            if (!EnsureTransport())
            {
                SafeInvoke(_onError, "LoreMind transport not available. Check configuration in Window > LoreMind > Control Panel.");
                return null;
            }

            if (string.IsNullOrEmpty(entityMindId))
            {
                LoreMindLogger.LogError(LogCategory.Lore,
                    $"[EntityMind:{npcName}] entityMindId is required. Select an Entity Mind from the dropdown in the inspector.");
                SafeInvoke(_onError, "Entity Mind ID is required. Select an Entity Mind in the inspector.");
                return null;
            }

            var request = new NPCRespondRequest { text = playerText, entityMindId = entityMindId };

            IsProcessing = true;
            NPCResponse response;
            try
            {
                using (var cts = Application.isPlaying
                           ? CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken, Application.exitCancellationToken)
                           : new CancellationTokenSource())
                {
                    response = await _transport.SendRequestAsync(request, cts.Token);
                }
            }
            catch (Exception ex)
            {
                LoreMindLogger.LogError(LogCategory.Lore, $"[EntityMind:{npcName}] Exception: {ex.Message}");
                response = new NPCResponse { success = false, error = LoreMindErrorCodes.TransportError, message = ex.Message };
            }
            finally
            {
                IsProcessing = false;
            }

            // Destroyed while waiting: fire no events on the dead object
            if (this == null)
                return response;

            LastResponse = response;

            if (response != null && response.success)
            {
                SafeInvoke(_onResponseReceived, response.response);
                SafeInvoke(_onResponseReceivedAdvanced, response);
            }
            else
            {
                string errorMessage = response?.message ?? response?.error ?? "Unknown error";
                LoreMindLogger.LogWarning(LogCategory.Lore,
                    $"[EntityMind:{npcName}] Request failed: {errorMessage}");
                SafeInvoke(_onError, errorMessage);
            }

            return response;
        }

        /// <summary>
        /// Fire-and-forget version that triggers events.
        /// </summary>
        /// <param name="playerText">Text input from the player</param>
        public async void Respond(string playerText)
        {
            await RespondAsync(playerText);
        }

        #endregion

        #region Private Methods

        private bool EnsureTransport()
        {
            if (_transport != null)
                return true;

            var settings = LoreMindProjectSettings.Instance;
            if (settings == null)
            {
                LoreMindLogger.LogError(LogCategory.Lore,
                    "[EntityMind] LoreMindProjectSettings not found");
                return false;
            }

            _transport = settings.CreateTransport();
            return _transport != null;
        }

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

        #endregion
    }
}
