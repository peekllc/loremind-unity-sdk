using System;
using System.Threading.Tasks;
using Peek.LoreMind.Core;
using Peek.LoreMind.Data;

namespace Peek.LoreMind.Voice
{
    /// <summary>
    /// The state machine behind LoreMindVoiceInput: one finished capture in, exactly one
    /// outcome out, and <see cref="IsTranscribing"/> always back to false afterwards,
    /// whatever the speech-to-text provider does (returns text, null, empty, or throws).
    /// Kept free of Unity components.
    /// </summary>
    internal sealed class VoiceTranscriptionFlow
    {
        /// <summary>How one capture ended.</summary>
        internal enum Outcome
        {
            /// <summary>Text was recognized and accepted.</summary>
            Transcribed,
            /// <summary>The recording was empty or shorter than the minimum (an accidental tap). No error.</summary>
            Ignored,
            /// <summary>Nothing usable was recognized (no text, or shorter than the minimum length).</summary>
            NoSpeech,
            /// <summary>Speech-to-text failed (no provider, or it threw).</summary>
            Failed,
            /// <summary>A transcription was already running; this capture was dropped.</summary>
            Busy
        }

        internal const string NoSpeechMessage = "No speech was recognized. Please try again.";

        private readonly Func<VoiceCaptureResult, Task<string>> _transcribe;

        /// <summary>Recordings shorter than this (seconds) are ignored as accidental taps.</summary>
        public float MinRecordingSeconds { get; set; }

        /// <summary>Recognized text shorter than this is treated as noise.</summary>
        public int MinimumTextLength { get; set; }

        /// <summary>True while a capture is being transcribed.</summary>
        public bool IsTranscribing { get; private set; }

        /// <summary>The last accepted transcription.</summary>
        public string LastTranscription { get; private set; }

        /// <summary>Raised with the accepted text.</summary>
        public event Action<string> Transcribed;

        /// <summary>Raised with a human-readable message when a capture yields no usable text.</summary>
        public event Action<string> Error;

        /// <param name="transcribe">Turns a capture into text; may return null or throw</param>
        public VoiceTranscriptionFlow(Func<VoiceCaptureResult, Task<string>> transcribe)
        {
            _transcribe = transcribe ?? throw new ArgumentNullException(nameof(transcribe));
        }

        /// <summary>
        /// Transcribes one finished capture. Never throws.
        /// </summary>
        /// <returns>The outcome and the accepted text (null unless Transcribed)</returns>
        public async Task<(Outcome outcome, string text)> HandleCaptureAsync(VoiceCaptureResult capture)
        {
            if (capture == null || !capture.HasAudio)
            {
                LoreMindLogger.LogDebug(LogCategory.Voice, "[LoreMindVoiceInput] Capture completed with no audio");
                return (Outcome.Ignored, null);
            }

            if (capture.Duration < MinRecordingSeconds)
            {
                LoreMindLogger.LogDebug(LogCategory.Voice,
                    $"[LoreMindVoiceInput] Recording too short ({capture.Duration:F2}s < {MinRecordingSeconds}s)");
                return (Outcome.Ignored, null);
            }

            if (IsTranscribing)
            {
                LoreMindLogger.LogWarning(LogCategory.Voice, "[LoreMindVoiceInput] Already transcribing; capture dropped");
                return (Outcome.Busy, null);
            }

            IsTranscribing = true;
            string text;
            try
            {
                LoreMindLogger.LogDebug(LogCategory.Voice,
                    $"[LoreMindVoiceInput] Transcribing {capture.Duration:F2}s of audio");
                text = await _transcribe(capture);
            }
            catch (Exception ex)
            {
                IsTranscribing = false;
                LoreMindLogger.LogError(LogCategory.Voice, $"[LoreMindVoiceInput] Transcription failed: {ex.Message}");
                Raise(Error, $"Transcription failed: {ex.Message}");
                return (Outcome.Failed, null);
            }

            IsTranscribing = false;

            text = text?.Trim();
            if (string.IsNullOrEmpty(text) || text.Length < MinimumTextLength)
            {
                LoreMindLogger.LogDebug(LogCategory.Voice, "[LoreMindVoiceInput] No usable speech recognized");
                Raise(Error, NoSpeechMessage);
                return (Outcome.NoSpeech, null);
            }

            LastTranscription = text;
            LoreMindLogger.LogDebug(LogCategory.Voice,
                $"[LoreMindVoiceInput] Transcribed: '{LoreMindLogger.Content(text)}'");
            Raise(Transcribed, text);
            return (Outcome.Transcribed, text);
        }

        private static void Raise(Action<string> handler, string value)
        {
            if (handler == null) return;
            try
            {
                handler(value);
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogException(ex);
            }
        }
    }
}
