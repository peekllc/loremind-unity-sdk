using UnityEngine;
using UnityEngine.UI;
using Peek.LoreMind;
using Peek.LoreMind.Cloud.Data;
using Peek.LoreMind.Core;

namespace Peek.LoreMind.Examples
{
    /// <summary>
    /// Simple demonstration of text-based NPC interaction.
    /// Shows the basic API-first approach without voice input.
    /// </summary>
    public class SimpleNPCDemo : MonoBehaviour
    {
        [Header("NPC Reference")]
        [Tooltip("The LoreMindNPC to interact with")]
        [SerializeField] private LoreMindNPC npc;

        [Header("UI References")]
        [SerializeField] private InputField playerInputField;
        [SerializeField] private Text npcResponseText;
        [SerializeField] private Text statusText;
        [SerializeField] private Button sendButton;

        private void Start()
        {
            // Auto-find NPC if not assigned
            if (npc == null)
            {
                npc = FindFirstObjectByType<LoreMindNPC>();
            }

            if (npc == null)
            {
                LoreMindLogger.LogError(LogCategory.General, "SimpleNPCDemo: No LoreMindNPC found in scene!");
                enabled = false;
                return;
            }

            // Subscribe to NPC events
            npc.OnResponseReceived.AddListener(HandleResponse);
            npc.OnError.AddListener(HandleError);

            // Setup button
            if (sendButton != null)
            {
                sendButton.onClick.AddListener(SendMessage);
            }

            // Allow Enter key to send
            if (playerInputField != null)
            {
                playerInputField.onEndEdit.AddListener(_ => SendMessage());
            }

            UpdateStatus("Ready - Type a message and press Send");
        }

        private void OnDestroy()
        {
            if (npc != null)
            {
                npc.OnResponseReceived.RemoveListener(HandleResponse);
                npc.OnError.RemoveListener(HandleError);
            }
        }

        /// <summary>
        /// Send the current input to the NPC.
        /// </summary>
        public void SendMessage()
        {
            if (npc == null || playerInputField == null)
                return;

            // onEndEdit also fires when the field loses focus: never send a second
            // message while the NPC is still answering (it would only get BUSY)
            if (npc.IsProcessing)
                return;

            string message = playerInputField.text.Trim();
            if (string.IsNullOrEmpty(message))
                return;

            // Clear input
            playerInputField.text = "";

            // Update status
            UpdateStatus("Thinking...");

            // Disable send while processing
            if (sendButton != null)
                sendButton.interactable = false;

            // Send to NPC (fire-and-forget, response comes via event)
            npc.Respond(message);

            LoreMindLogger.LogDebug(LogCategory.General, $"SimpleNPCDemo: Sent: {message}");
        }

        /// <summary>
        /// Alternative: await RespondAsync when you need the full response data.
        /// RespondAsync also raises the NPC's events, so the UI is updated once, by
        /// HandleResponse / HandleError; this method only reads the extra data.
        /// RespondAsync never throws and never returns null: failures come back as a
        /// response with success = false and an error code.
        /// </summary>
        public async void SendMessageAsync()
        {
            if (npc == null || playerInputField == null)
                return;

            // onEndEdit also fires when the field loses focus: never send a second
            // message while the NPC is still answering (it would only get BUSY)
            if (npc.IsProcessing)
                return;

            string message = playerInputField.text.Trim();
            if (string.IsNullOrEmpty(message))
                return;

            playerInputField.text = "";
            UpdateStatus("Thinking...");

            if (sendButton != null)
                sendButton.interactable = false;

            // The UI is updated by HandleResponse / HandleError (the NPC's events)
            NPCResponse response = await npc.RespondAsync(message);

            if (response.success)
            {
                LoreMindLogger.LogDebug(LogCategory.General,
                    $"SimpleNPCDemo: Response received from {response.character}");
            }
            else
            {
                LoreMindLogger.LogDebug(LogCategory.General,
                    $"SimpleNPCDemo: Request failed with {response.error}");
            }
        }

        private void HandleResponse(string responseText)
        {
            UpdateResponse(responseText);
            UpdateStatus("Ready");

            if (sendButton != null)
                sendButton.interactable = true;
        }

        private void HandleError(string error)
        {
            UpdateResponse($"*Error: {error}*");
            UpdateStatus("Error occurred");

            if (sendButton != null)
                sendButton.interactable = true;
        }

        private void UpdateResponse(string text)
        {
            if (npcResponseText != null)
            {
                // NPC and error text is never trusted as markup (see ChatUIManager)
                npcResponseText.text = ChatUIManager.EscapeRichText(text);
            }
        }

        private void UpdateStatus(string text)
        {
            if (statusText != null)
            {
                statusText.text = text;
            }
        }
    }
}
