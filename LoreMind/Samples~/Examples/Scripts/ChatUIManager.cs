using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Peek.LoreMind;
using Peek.LoreMind.Cloud.Data;
using Peek.LoreMind.Voice;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine.InputSystem.UI;
#endif

namespace Peek.LoreMind.Examples
{
    /// <summary>
    /// Manages the chat UI for testing NPC conversations.
    /// Handles message display, input, and sends messages to connected NPCs.
    /// Integrates with voice input for push-to-talk transcription.
    ///
    /// Player and NPC text is shown with rich-text tags neutralized, so a reply that
    /// contains "&lt;color&gt;" or "&lt;size&gt;" cannot restyle the chat.
    /// </summary>
    public class ChatUIManager : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private InputField inputField;
        [SerializeField] private Button sendButton;
        [SerializeField] private Text chatMessagesText;
        [SerializeField] private ScrollRect scrollRect;

        [Header("Settings")]
        [SerializeField] private string playerName = "Player";
        [SerializeField] private Color playerColor = new Color(0.3f, 0.69f, 0.31f); // Green
        [SerializeField] private Color npcColor = new Color(0.13f, 0.59f, 0.95f); // Blue
        [SerializeField] private int maxMessages = 50;
        [SerializeField] private KeyCode sendKey = KeyCode.Return;
        [SerializeField] private KeyCode exitChatKey = KeyCode.Escape;

        [Header("NPC Reference")]
        [SerializeField] private LoreMindNPC targetNPC;
        [SerializeField] private string npcDisplayName = "NPC";

        [Header("Voice Input (Optional)")]
        [SerializeField] private LoreMindVoiceInput voiceInput;

        private List<ChatMessage> messages = new List<ChatMessage>();
        private bool waitingForResponse;
        private bool isChatActive;
        private CursorLockMode previousLockState;
        private bool previousCursorVisible;

        private struct ChatMessage
        {
            public string senderName;
            public string message;
            public bool isPlayer;
        }

        private void Awake()
        {
            UseInputSystemUIModuleIfNeeded();
        }

        /// <summary>
        /// The example scene's EventSystem uses StandaloneInputModule, which throws every
        /// frame when the project's Active Input Handling is "Input System Package (New)"
        /// only. In that case swap it for the Input System's UI module at runtime, so the
        /// scene works in both setups without editing the scene file.
        /// https://docs.unity3d.com/Packages/com.unity.inputsystem@1.11/manual/UISupport.html
        /// </summary>
        private static void UseInputSystemUIModuleIfNeeded()
        {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            var legacyModule = FindFirstObjectByType<StandaloneInputModule>();
            if (legacyModule == null)
                return;

            var eventSystemObject = legacyModule.gameObject;
            // Disable first: Destroy only takes effect after this frame's Update
            legacyModule.enabled = false;
            Destroy(legacyModule);

            if (eventSystemObject.GetComponent<InputSystemUIInputModule>() == null)
            {
                var module = eventSystemObject.AddComponent<InputSystemUIInputModule>();
                module.AssignDefaultActions();
            }
#endif
        }

        private void Start()
        {
            SetupUI();

            if (sendButton != null)
            {
                sendButton.onClick.AddListener(OnSendButtonClicked);
            }

            if (inputField != null)
            {
                inputField.onEndEdit.AddListener(OnInputSubmit);
            }

            // Subscribe to NPC events
            if (targetNPC != null)
            {
                targetNPC.OnResponseReceived.AddListener(OnNPCResponse);
                targetNPC.OnError.AddListener(OnNPCError);
                targetNPC.OnRequestFinished.AddListener(OnNPCRequestFinished);
            }

            // Subscribe to voice input events
            if (voiceInput != null)
            {
                voiceInput.OnTranscription.AddListener(OnVoiceTranscription);
                voiceInput.OnCaptureStarted.AddListener(OnVoiceCaptureStarted);
                voiceInput.OnCaptureStopped.AddListener(OnVoiceCaptureStopped);
            }

            // Focus input by default
            ActivateChat();
        }

        private void OnDestroy()
        {
            // Unsubscribe from NPC events
            if (targetNPC != null)
            {
                targetNPC.OnResponseReceived.RemoveListener(OnNPCResponse);
                targetNPC.OnError.RemoveListener(OnNPCError);
                targetNPC.OnRequestFinished.RemoveListener(OnNPCRequestFinished);
            }

            // Unsubscribe from voice input events
            if (voiceInput != null)
            {
                voiceInput.OnTranscription.RemoveListener(OnVoiceTranscription);
                voiceInput.OnCaptureStarted.RemoveListener(OnVoiceCaptureStarted);
                voiceInput.OnCaptureStopped.RemoveListener(OnVoiceCaptureStopped);
            }
        }

        private void SetupUI()
        {
            if (chatMessagesText != null)
            {
                chatMessagesText.text = "";
            }

            if (inputField != null)
            {
                inputField.text = "";
            }
        }

        private void Update()
        {
            if (inputField == null)
                return;

#if ENABLE_LEGACY_INPUT_MANAGER
            // KeyCode-based send/exit hotkeys rely on the legacy Input Manager.
            // Enter key handling
            if (Input.GetKeyDown(sendKey))
            {
                if (inputField.isFocused)
                {
                    // Input is focused - send the message
                    if (!waitingForResponse)
                    {
                        SendMessage();
                    }
                }
                else
                {
                    // Input is not focused - focus it
                    ActivateChat();
                }
            }
            // Escape exits chat mode (unfocuses input)
            else if (Input.GetKeyDown(exitChatKey) && isChatActive)
            {
                DeactivateChat();
            }
#else
            // Active Input Handling = "Input System Package (New)" only — the legacy
            // Input Manager is unavailable, so KeyCode-based hotkeys can't run. Wire
            // your own InputAction handlers to call SendMessage() / ActivateChat() /
            // DeactivateChat() if you want the same UX in this example.
#endif
        }

        private void ActivateChat()
        {
            isChatActive = true;

            // Store previous cursor state
            previousLockState = Cursor.lockState;
            previousCursorVisible = Cursor.visible;

            // Unlock and show cursor
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            // Focus the input field
            if (inputField != null)
            {
                inputField.ActivateInputField();
                inputField.Select();
            }
        }

        private void DeactivateChat()
        {
            isChatActive = false;

            // Restore previous cursor state
            Cursor.lockState = previousLockState;
            Cursor.visible = previousCursorVisible;

            // Deselect input field
            if (inputField != null)
            {
                inputField.DeactivateInputField();
            }
        }

        private void OnSendButtonClicked()
        {
            SendMessage();
        }

        private void OnInputSubmit(string text)
        {
            SendMessage();
        }

        private void SendMessage()
        {
            if (inputField == null || string.IsNullOrWhiteSpace(inputField.text))
                return;

            if (waitingForResponse)
            {
                AddSystemMessage("Please wait for the current response...");
                return;
            }

            string messageText = inputField.text.Trim();
            AddPlayerMessage(messageText);
            inputField.text = "";
            inputField.ActivateInputField();

            // Send to NPC if connected
            SendToNPC(messageText);
        }

        /// <summary>
        /// Send a message directly (used by voice input).
        /// </summary>
        public void SendMessageDirect(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return;

            if (waitingForResponse)
            {
                AddSystemMessage("Please wait for the current response...");
                return;
            }

            AddPlayerMessage(message);
            SendToNPC(message);
        }

        private void SendToNPC(string message)
        {
            if (targetNPC == null)
            {
                AddSystemMessage("No NPC connected. Assign a LoreMindNPC in the inspector.");
                return;
            }

            waitingForResponse = true;
            // Respond fires OnResponseReceived (reply) or OnError (failure), then
            // OnRequestFinished exactly once for every request, success or not
            targetNPC.Respond(message);
        }

        private void OnNPCResponse(string response)
        {
            AddNPCMessage(npcDisplayName, response);
        }

        private void OnNPCError(string error)
        {
            AddSystemMessage($"Error: {error}");
        }

        private void OnNPCRequestFinished(NPCResponse response)
        {
            // Every request ends here, including empty text and configuration errors,
            // so the chat can never stay stuck on "Please wait"
            waitingForResponse = targetNPC != null && targetNPC.IsProcessing;
        }

        #region Voice Input Handlers

        private void OnVoiceTranscription(string transcribedText)
        {
            // Auto-send the transcribed text
            SendMessageDirect(transcribedText);
        }

        private void OnVoiceCaptureStarted()
        {
            // Could show a recording indicator here
        }

        private void OnVoiceCaptureStopped()
        {
            // Could hide recording indicator here
        }

        #endregion

        public void AddPlayerMessage(string message)
        {
            AddMessage(playerName, message, true);
        }

        public void AddNPCMessage(string npcName, string message)
        {
            AddMessage(npcName, message, false);
        }

        public void AddSystemMessage(string message)
        {
            messages.Add(new ChatMessage
            {
                senderName = "",
                message = $"<color=#888888><i>{EscapeRichText(message)}</i></color>",
                isPlayer = false
            });
            RefreshChatDisplay();
        }

        private void AddMessage(string senderName, string message, bool isPlayer)
        {
            messages.Add(new ChatMessage
            {
                senderName = EscapeRichText(senderName),
                message = EscapeRichText(message),
                isPlayer = isPlayer
            });

            // Limit message count
            while (messages.Count > maxMessages)
            {
                messages.RemoveAt(0);
            }

            RefreshChatDisplay();
        }

        private void RefreshChatDisplay()
        {
            if (chatMessagesText == null)
                return;

            var sb = new System.Text.StringBuilder();

            foreach (var msg in messages)
            {
                if (string.IsNullOrEmpty(msg.senderName))
                {
                    // System message
                    sb.AppendLine(msg.message);
                }
                else
                {
                    string colorHex = msg.isPlayer ? ColorUtility.ToHtmlStringRGB(playerColor) : ColorUtility.ToHtmlStringRGB(npcColor);
                    sb.AppendLine($"<color=#{colorHex}>{msg.senderName}:</color> {msg.message}");
                }
            }

            chatMessagesText.text = sb.ToString();

            // Scroll to bottom
            if (scrollRect != null && scrollRect.content != null)
            {
                Canvas.ForceUpdateCanvases();
                scrollRect.verticalNormalizedPosition = 0f;
            }
        }

        /// <summary>
        /// Neutralizes uGUI rich-text tags in player, NPC and error text by replacing
        /// "&lt;" with a look-alike character, so only this script's own color tags apply.
        /// https://docs.unity3d.com/Packages/com.unity.ugui@2.0/manual/StyledText.html
        /// </summary>
        internal static string EscapeRichText(string text)
        {
            return string.IsNullOrEmpty(text) ? text : text.Replace("<", "\u2039");
        }

        /// <summary>
        /// Set the target NPC at runtime.
        /// </summary>
        public void SetTargetNPC(LoreMindNPC npc, string displayName = null)
        {
            // Unsubscribe from old NPC
            if (targetNPC != null)
            {
                targetNPC.OnResponseReceived.RemoveListener(OnNPCResponse);
                targetNPC.OnError.RemoveListener(OnNPCError);
                targetNPC.OnRequestFinished.RemoveListener(OnNPCRequestFinished);
            }

            targetNPC = npc;
            waitingForResponse = npc != null && npc.IsProcessing;

            if (npc != null)
            {
                npcDisplayName = string.IsNullOrEmpty(displayName) ? npc.gameObject.name : displayName;
                npc.OnResponseReceived.AddListener(OnNPCResponse);
                npc.OnError.AddListener(OnNPCError);
                npc.OnRequestFinished.AddListener(OnNPCRequestFinished);
            }
        }

        public void ClearChat()
        {
            messages.Clear();
            RefreshChatDisplay();
        }
    }
}
