#if LOREMIND_WHISPER
using System;
using System.Threading.Tasks;
using Whisper;
using Peek.LoreMind.Core;

namespace Peek.LoreMind.Services
{
    /// <summary>
    /// Adapter for Whisper STT provider (local, offline, FREE).
    /// Requires com.whisper.unity package.
    ///
    /// <see cref="TranscribeAsync"/> returns null only when Whisper ran and recognized no
    /// speech. When it cannot run at all (no WhisperManager in the loaded scenes, or the
    /// model failed to load) it throws, so LoreMindVoiceInput reports "Transcription
    /// failed" instead of "No speech was recognized".
    /// </summary>
    public class WhisperSpeechToTextAdapter : ISpeechToTextProvider
    {
        private const int WhisperSampleRate = 16000;

        private readonly string _language;
        private WhisperManager _whisperManager;
        private bool _isInitialized;

        public bool IsReady => _isInitialized && _whisperManager != null;
        public string ProviderName => "Whisper (Local - FREE)";

        /// <summary>
        /// Creates the adapter. WhisperManager is found in the scene in InitializeAsync().
        /// </summary>
        public WhisperSpeechToTextAdapter() : this(null)
        {
        }

        /// <summary>
        /// Creates the adapter with a transcription language.
        /// </summary>
        /// <param name="language">Whisper language code (for example "en", "de"; "auto" detects it).
        /// Null or empty keeps the language set on the WhisperManager component.</param>
        public WhisperSpeechToTextAdapter(string language)
        {
            _language = string.IsNullOrWhiteSpace(language) ? null : language.Trim();
        }

        /// <summary>Uses <paramref name="manager"/> instead of searching the scene (tests).</summary>
        internal WhisperSpeechToTextAdapter(string language, WhisperManager manager) : this(language)
        {
            _whisperManager = manager;
        }

        /// <summary>
        /// Applies the project's language to the WhisperManager. An empty setting keeps
        /// the component's own language.
        /// WhisperManager.language: "Output text language. Use empty or "auto" for auto-detection."
        /// </summary>
        internal void ApplyLanguage()
        {
            if (_language != null && _whisperManager != null)
                _whisperManager.language = _language;
        }

        public Task<bool> InitializeAsync()
        {
            try
            {
                // Looked up again whenever it is missing or was destroyed (for example a
                // scene change), so a WhisperManager in a scene loaded later is found too
                if (_whisperManager == null)
                    _whisperManager = UnityEngine.Object.FindFirstObjectByType<WhisperManager>();

                if (_whisperManager == null)
                {
                    LoreMindLogger.LogError(LogCategory.SpeechToText,
                        "[WhisperSTT] WhisperManager not found in the loaded scenes. " +
                        "Add WhisperManager component to a GameObject in your scene, or use the 'Add WhisperManager' button in the provider settings inspector.");
                    return Task.FromResult(false);
                }

                ApplyLanguage();

                // Start loading the model when the WhisperManager has not (its "Init On
                // Awake" option off). Without this, GetTextAsync logs "isn't loaded" and
                // returns null, which would look like silence.
                if (!_whisperManager.IsLoaded && !_whisperManager.IsLoading)
                    _ = _whisperManager.InitModel();

                _isInitialized = true;
                LoreMindLogger.LogInitialization(LogCategory.SpeechToText,
                    $"[WhisperSTT] Whisper STT initialized (Local, FREE), language '{_whisperManager.language}'");

                return Task.FromResult(true);
            }
            catch (Exception ex)
            {
                LoreMindLogger.LogError(LogCategory.SpeechToText, $"[WhisperSTT] Failed to initialize Whisper: {ex.Message}");
                return Task.FromResult(false);
            }
        }

        public async Task<string> TranscribeAsync(float[] audioData, int sampleRate, int channels)
        {
            if (!IsReady)
            {
                // Try again: the WhisperManager may have arrived with a scene loaded later
                await InitializeAsync();
                if (!IsReady)
                    throw new InvalidOperationException(
                        "Whisper is not ready: no WhisperManager was found in the loaded scenes.");
            }

            // Convert to mono if stereo
            float[] monoData = channels == 2
                ? AudioConverter.StereoToMono(audioData)
                : audioData;

            // Resample to 16kHz if needed (Whisper expects 16kHz)
            if (sampleRate != WhisperSampleRate)
            {
                monoData = AudioConverter.Resample(monoData, sampleRate, WhisperSampleRate);
            }

            // Transcribe the samples directly (no AudioClip to create and leak).
            // GetTextAsync waits for a model still loading; it returns null when the model
            // is not loaded (missing or broken model file) or whisper failed.
            var result = await _whisperManager.GetTextAsync(monoData, WhisperSampleRate, 1);
            if (result == null)
            {
                throw new InvalidOperationException(
                    "Whisper could not transcribe: the model is not loaded (check the WhisperManager's model path) " +
                    "or whisper failed. See the Console for whisper.unity's error.");
            }

            if (!string.IsNullOrEmpty(result.Result))
            {
                LoreMindLogger.LogDebug(LogCategory.SpeechToText,
                    $"[WhisperSTT] Transcription: '{LoreMindLogger.Content(result.Result)}'");
                return result.Result.Trim();
            }

            LoreMindLogger.LogDebug(LogCategory.SpeechToText, "[WhisperSTT] Whisper recognized no speech.");
            return null;
        }

        public void Dispose()
        {
            _isInitialized = false;
            LoreMindLogger.LogDebug(LogCategory.SpeechToText, "[WhisperSTT] Whisper STT disposed.");
        }
    }
}
#endif
