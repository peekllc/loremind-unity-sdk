using UnityEngine;
using UnityEngine.Events;
using System;
using System.Threading.Tasks;
using Peek.LoreMind.Core;
using Peek.LoreMind.Data;
using Peek.LoreMind.Services;

namespace Peek.LoreMind
{
    /// <summary>
    /// Handles audio capture and speech-to-text transcription.
    /// This is a low-level component used by LoreMindVoiceInput.
    ///
    /// For most use cases, use LoreMindVoiceInput which provides:
    /// - Push-to-talk support
    /// - Auto-wiring to LoreMindNPC
    /// - Higher-level events
    /// </summary>
    [RequireComponent(typeof(MicrophoneInputHandler))]
    public class SpeechCaptureController : MonoBehaviour
    {
        #region Inspector Fields

        [Header("Events")]
        [Tooltip("Fired when StopCapture() is called. Provides captured audio for transcription.")]
        [SerializeField] private UnityEvent<VoiceCaptureResult> _onCaptureComplete = new UnityEvent<VoiceCaptureResult>();

        [Tooltip("Fired when TranscribeAsync() recognizes text. Not fired when nothing was recognized or transcription failed (TranscribeAsync then returns null).")]
        [SerializeField] private UnityEvent<string> _onTranscriptionComplete = new UnityEvent<string>();

        #endregion

        #region Public Properties

        /// <summary>
        /// Is audio currently being captured for transcription?
        /// </summary>
        public bool IsCapturing { get; private set; }

        /// <summary>
        /// Duration of the current capture in seconds (real time, measured even while no
        /// audio arrives), or of the last finished capture.
        /// </summary>
        public float CaptureDuration
        {
            get => IsCapturing ? Time.unscaledTime - _captureStartTime : _lastCaptureDuration;
            private set => _lastCaptureDuration = value;
        }

        private float _lastCaptureDuration;

        /// <summary>
        /// Event fired when audio capture completes.
        /// </summary>
        public UnityEvent<VoiceCaptureResult> OnCaptureComplete => _onCaptureComplete;

        /// <summary>
        /// Event fired when TranscribeAsync recognizes text. It is not fired when nothing
        /// was recognized or transcription failed; TranscribeAsync then returns null.
        /// </summary>
        public UnityEvent<string> OnTranscriptionComplete => _onTranscriptionComplete;

        /// <summary>
        /// Raised when an open capture is discarded by <see cref="CancelCapture"/>,
        /// including when this component is disabled mid-capture. OnCaptureComplete is
        /// not raised for that capture, so anything waiting for it (such as
        /// LoreMindVoiceInput.CaptureAndTranscribeAsync) listens to this instead.
        /// </summary>
        public event Action OnCaptureCancelled;

        #endregion

        #region Private Fields

        private MicrophoneInputHandler _inputHandler;

        // Capture state
        private float _captureStartTime;
        private float[] _capturedAudioBuffer;
        private int _capturedSampleCount;
        private float _capturePeakDB;
        private float _captureAverageDB;
        private float _captureDBSum;
        private int _captureDBCount;
        private int _maxCaptureSamples;
        private int _captureSampleRate;   // rate of the audio actually received (0 = none yet)

        /// <summary>Longest capture kept, in seconds, at whatever sample rate the microphone runs.</summary>
        public const int MaxCaptureSeconds = 30;

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            _inputHandler = GetComponent<MicrophoneInputHandler>();
        }

        private void OnEnable()
        {
            // Subscribe to audio data events for buffering during capture
            _inputHandler.OnVoiceCaptureData += HandleVoiceCaptureData;
        }

        private void OnDisable()
        {
            _inputHandler.OnVoiceCaptureData -= HandleVoiceCaptureData;

            // No audio arrives while disabled: an open capture is discarded, not left
            // running (IsCapturing would otherwise stay true with nothing recorded)
            if (IsCapturing)
                CancelCapture();
        }

        #endregion

        #region Public Methods - Capture Control

        /// <summary>
        /// Start capturing audio for transcription.
        /// Call StopCapture() when done to receive the captured audio via OnCaptureComplete.
        /// </summary>
        public void StartCapture()
        {
            StartCaptureInternal();
        }

        /// <summary>
        /// Stop capturing audio and fire OnCaptureComplete with the captured audio.
        /// </summary>
        public void StopCapture()
        {
            StopCaptureInternal();
        }

        /// <summary>
        /// Stop capturing and discard the audio. OnCaptureComplete is not fired, so the
        /// capture is never transcribed; OnCaptureCancelled is fired instead.
        /// </summary>
        public void CancelCapture()
        {
            if (!IsCapturing)
                return;

            CaptureDuration = Time.unscaledTime - _captureStartTime;
            IsCapturing = false;
            _capturedSampleCount = 0;
            LoreMindLogger.LogDebug(LogCategory.SpeechToText, "Capture cancelled; audio discarded");

            try
            {
                OnCaptureCancelled?.Invoke();
            }
            catch (Exception ex)
            {
                // A listener's bug must not stop the cancel (it may run from OnDisable)
                Debug.LogException(ex);
            }
        }

        #endregion

        #region Public Methods - Transcription

        /// <summary>
        /// Transcribe audio from a capture result.
        /// The result will be returned and also fired via OnTranscriptionComplete event.
        /// </summary>
        /// <param name="capture">Captured audio to transcribe</param>
        /// <returns>Transcribed text, or null if transcription failed</returns>
        public async Task<string> TranscribeAsync(VoiceCaptureResult capture)
        {
            if (capture == null || !capture.HasAudio)
            {
                LoreMindLogger.LogWarning(LogCategory.SpeechToText, "TranscribeAsync called with null or empty capture");
                return null;
            }

            return await TranscribeAsync(capture.AudioData, capture.SampleRate);
        }

        /// <summary>
        /// Transcribe raw audio data.
        /// The result will be returned and also fired via OnTranscriptionComplete event.
        /// </summary>
        /// <param name="audioData">Raw audio samples</param>
        /// <param name="sampleRate">Sample rate in Hz</param>
        /// <returns>Transcribed text, or null if transcription failed</returns>
        public async Task<string> TranscribeAsync(float[] audioData, int sampleRate)
        {
            if (audioData == null || audioData.Length == 0)
            {
                LoreMindLogger.LogWarning(LogCategory.SpeechToText, "TranscribeAsync called with null or empty audio data");
                return null;
            }

            try
            {
                return await TranscribeOrThrowAsync(audioData, sampleRate);
            }
            catch (Exception ex)
            {
                LoreMindLogger.LogError(LogCategory.SpeechToText, $"Transcription failed: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Like TranscribeAsync, but a missing provider or a provider failure throws, so
        /// callers can tell "failed" from "nothing recognized" (null or empty).
        /// </summary>
        internal async Task<string> TranscribeOrThrowAsync(float[] audioData, int sampleRate)
        {
            var sttProvider = _inputHandler != null ? _inputHandler.GetSTTProvider() : null;
            if (sttProvider == null)
            {
                throw new InvalidOperationException(
                    "No speech-to-text provider is ready. Enable Whisper in Window > LoreMind > Control Panel > Voice tab " +
                    "and add a WhisperManager to the scene.");
            }

            string result = await sttProvider.TranscribeAsync(audioData, sampleRate, 1);

            if (!string.IsNullOrEmpty(result))
            {
                _onTranscriptionComplete?.Invoke(result);
            }

            return result;
        }

        #endregion

        #region Private Methods - Capture

        private void StartCaptureInternal()
        {
            if (IsCapturing)
            {
                LoreMindLogger.LogWarning(LogCategory.SpeechToText, "StartCaptureInternal() called but already capturing.");
                return;
            }

            IsCapturing = true;
            _captureStartTime = Time.unscaledTime;
            CaptureDuration = 0f;
            _capturedSampleCount = 0;
            _capturePeakDB = -60f;
            _captureAverageDB = -60f;
            _captureDBSum = 0f;
            _captureDBCount = 0;
            _captureSampleRate = 0;

            // Size the buffer for the microphone's actual sample rate
            int sampleRate = _inputHandler != null && _inputHandler.SampleRate > 0 ? _inputHandler.SampleRate : 16000;
            _maxCaptureSamples = sampleRate * MaxCaptureSeconds;
            if (_capturedAudioBuffer == null || _capturedAudioBuffer.Length != _maxCaptureSamples)
            {
                _capturedAudioBuffer = new float[_maxCaptureSamples];
            }

            LoreMindLogger.LogDebug(LogCategory.SpeechToText, "Capture started");
        }

        private void StopCaptureInternal()
        {
            if (!IsCapturing)
            {
                return; // Silently return - may be called when not capturing in edge cases
            }

            IsCapturing = false;
            CaptureDuration = Time.unscaledTime - _captureStartTime;

            // Calculate average dB
            if (_captureDBCount > 0)
            {
                _captureAverageDB = _captureDBSum / _captureDBCount;
            }

            // Create result with captured audio
            float[] audioData = null;
            if (_capturedSampleCount > 0 && _capturedAudioBuffer != null)
            {
                audioData = new float[_capturedSampleCount];
                Array.Copy(_capturedAudioBuffer, audioData, _capturedSampleCount);
            }

            // The rate the audio was recorded at (the microphone may not run at the
            // configured rate), falling back to the handler's rate
            int sampleRate = _captureSampleRate > 0
                ? _captureSampleRate
                : (_inputHandler != null && _inputHandler.SampleRate > 0 ? _inputHandler.SampleRate : 16000);

            var result = new VoiceCaptureResult(
                audioData: audioData,
                sampleRate: sampleRate,
                channels: 1,
                peakDB: _capturePeakDB,
                averageDB: _captureAverageDB
            );

            LoreMindLogger.LogDebug(LogCategory.SpeechToText,
                $"Capture stopped. Duration: {CaptureDuration:F2}s, Samples: {_capturedSampleCount}");

            // Fire event
            _onCaptureComplete?.Invoke(result);
        }

        #endregion

        #region Event Handlers

        private void HandleVoiceCaptureData(object sender, AudioCaptureEventArgs e)
        {
            // Buffer audio if currently capturing
            if (IsCapturing && e.AudioData != null && e.AudioData.Length > 0)
            {
                int samplesToAdd = e.AudioData.Length;
                int spaceAvailable = _maxCaptureSamples - _capturedSampleCount;

                if (spaceAvailable > 0)
                {
                    if (e.SampleRate > 0)
                        _captureSampleRate = e.SampleRate;
                    int samplesToCopy = Math.Min(samplesToAdd, spaceAvailable);
                    Array.Copy(e.AudioData, 0, _capturedAudioBuffer, _capturedSampleCount, samplesToCopy);
                    _capturedSampleCount += samplesToCopy;

                    // Track peak dB
                    if (e.DecibelLevel > _capturePeakDB)
                    {
                        _capturePeakDB = e.DecibelLevel;
                    }

                    // Accumulate for average dB
                    _captureDBSum += e.DecibelLevel;
                    _captureDBCount++;
                }
                else
                {
                    LoreMindLogger.LogWarning(LogCategory.SpeechToText,
                        $"Capture buffer full ({MaxCaptureSeconds} seconds max). Stopping capture.");
                    StopCaptureInternal();
                }

                // Update capture duration
                CaptureDuration = Time.unscaledTime - _captureStartTime;
            }
        }

        #endregion
    }
}
