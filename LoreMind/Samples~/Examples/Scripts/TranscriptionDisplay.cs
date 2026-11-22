using UnityEngine;
using UnityEngine.UI;
using Peek.LoreMind.Core;
using Peek.LoreMind.Voice;

namespace Peek.LoreMind.Examples
{
    /// <summary>
    /// Simple UI component to display speech-to-text transcriptions.
    /// Subscribes to LoreMindVoiceInput's transcription events and updates UI.
    /// </summary>
    public class TranscriptionDisplay : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("LoreMindVoiceInput to subscribe to for transcription events")]
        [SerializeField] private LoreMindVoiceInput voiceInput;

        [Tooltip("Text component to display the latest transcription")]
        [SerializeField] private Text transcriptionText;

        [Tooltip("Text component to display transcription history")]
        [SerializeField] private Text historyText;

        [Header("Settings")]
        [Tooltip("Maximum number of historical transcriptions to keep")]
        [SerializeField] private int maxHistoryEntries = 10;

        [Tooltip("Show timestamps with transcriptions")]
        [SerializeField] private bool showTimestamps = true;

        [Tooltip("Clear transcription text after this many seconds (0 = never)")]
        [SerializeField] private float clearAfterSeconds = 0f;

        private System.Collections.Generic.Queue<string> _historyQueue = new System.Collections.Generic.Queue<string>();
        private float _lastTranscriptionTime;

        private void OnValidate()
        {
            // Auto-find LoreMindVoiceInput if not assigned
            if (voiceInput == null)
            {
                voiceInput = FindFirstObjectByType<LoreMindVoiceInput>();
            }
        }

        private void Start()
        {
            if (voiceInput == null)
            {
                LoreMindLogger.LogError(LogCategory.Voice, "TranscriptionDisplay: No LoreMindVoiceInput assigned!", this);
                enabled = false;
                return;
            }

            if (transcriptionText == null)
            {
                LoreMindLogger.LogWarning(LogCategory.Voice, "TranscriptionDisplay: No transcription text component assigned.", this);
            }

            // Subscribe to transcription events
            voiceInput.OnTranscription.AddListener(OnTranscriptionReceived);
            LoreMindLogger.LogDebug(LogCategory.Voice, "TranscriptionDisplay: Subscribed to transcription events");

            // Initialize UI
            if (transcriptionText != null)
            {
                transcriptionText.text = "Waiting for speech...";
            }

            if (historyText != null)
            {
                historyText.text = "";
            }
        }

        private void OnDestroy()
        {
            // Unsubscribe from events
            if (voiceInput != null)
            {
                voiceInput.OnTranscription.RemoveListener(OnTranscriptionReceived);
            }
        }

        private void Update()
        {
            // Auto-clear transcription text after timeout
            if (clearAfterSeconds > 0 && transcriptionText != null)
            {
                if (Time.time - _lastTranscriptionTime > clearAfterSeconds)
                {
                    if (transcriptionText.text != "Waiting for speech...")
                    {
                        transcriptionText.text = "Waiting for speech...";
                    }
                }
            }
        }

        private void OnTranscriptionReceived(string transcription)
        {
            if (string.IsNullOrEmpty(transcription))
            {
                LoreMindLogger.LogWarning(LogCategory.Voice, "TranscriptionDisplay: Received empty transcription");
                return;
            }

            _lastTranscriptionTime = Time.time;

            // Update latest transcription text
            if (transcriptionText != null)
            {
                transcriptionText.text = transcription;
            }

            // Add to history
            AddToHistory(transcription);

            LoreMindLogger.LogDebug(LogCategory.Voice, $"TranscriptionDisplay: Transcription received: {transcription}");
        }

        private void AddToHistory(string transcription)
        {
            if (historyText == null)
                return;

            // Create history entry with optional timestamp
            string historyEntry = showTimestamps
                ? $"[{System.DateTime.Now:HH:mm:ss}] {transcription}"
                : transcription;

            // Add to queue
            _historyQueue.Enqueue(historyEntry);

            // Remove oldest if exceeding max
            while (_historyQueue.Count > maxHistoryEntries)
            {
                _historyQueue.Dequeue();
            }

            // Update history text
            UpdateHistoryDisplay();
        }

        private void UpdateHistoryDisplay()
        {
            if (historyText == null)
                return;

            // Build history string (newest at bottom)
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            foreach (string entry in _historyQueue)
            {
                sb.AppendLine(entry);
            }

            historyText.text = sb.ToString();
        }

        /// <summary>
        /// Clear all transcription history
        /// </summary>
        public void ClearHistory()
        {
            _historyQueue.Clear();
            if (historyText != null)
            {
                historyText.text = "";
            }
            if (transcriptionText != null)
            {
                transcriptionText.text = "Waiting for speech...";
            }
        }
    }
}
