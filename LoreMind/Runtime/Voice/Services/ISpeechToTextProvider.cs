using System.Threading.Tasks;
using UnityEngine;

namespace Peek.LoreMind.Services
{
    /// <summary>
    /// Interface for Speech-to-Text providers.
    /// Supports both local (Whisper) and cloud (LoreMind Cloud) implementations.
    /// </summary>
    public interface ISpeechToTextProvider
    {
        /// <summary>
        /// Transcribes audio data asynchronously.
        /// </summary>
        /// <param name="audioData">Raw audio samples (float[])</param>
        /// <param name="sampleRate">Sample rate (typically 16000 or 44100)</param>
        /// <param name="channels">Number of channels (1 for mono, 2 for stereo)</param>
        /// <returns>
        /// Transcribed text, or null/empty when no speech was recognized. Throw when
        /// transcription cannot run (provider not ready, model missing, engine error), so
        /// LoreMindVoiceInput reports a failure instead of "no speech".
        /// </returns>
        Task<string> TranscribeAsync(float[] audioData, int sampleRate, int channels);

        /// <summary>
        /// Initializes the provider (called once on startup).
        /// </summary>
        /// <returns>True if initialization succeeded, false otherwise</returns>
        Task<bool> InitializeAsync();

        /// <summary>
        /// Cleans up resources (called on shutdown).
        /// </summary>
        void Dispose();

        /// <summary>
        /// Returns true if the provider is ready to transcribe.
        /// </summary>
        bool IsReady { get; }

        /// <summary>
        /// Provider name for logging and UI display.
        /// </summary>
        string ProviderName { get; }
    }
}
