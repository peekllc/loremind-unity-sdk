#if LOREMIND_WHISPER
using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using Whisper;
using Peek.LoreMind.Core;

namespace Peek.LoreMind.Services
{
    /// <summary>
    /// Speech-to-text helpers: transcription with a WhisperManager, text cleanup, and
    /// audio checks. Kept so existing code compiles and works; new code should use
    /// <see cref="Voice.LoreMindVoiceInput"/>, which captures, transcribes and sends the
    /// text to an NPC.
    /// </summary>
    [Obsolete("Use LoreMindVoiceInput (capture and transcription) or WhisperSpeechToTextAdapter.")]
    public class SpeechToTextService
    {
        private readonly WhisperManager _whisperManager;

        /// <summary>
        /// Creates the service for a Whisper manager instance.
        /// </summary>
        /// <param name="whisperManager">WhisperManager component used for transcription</param>
        public SpeechToTextService(WhisperManager whisperManager)
        {
            _whisperManager = whisperManager;
        }

        /// <summary>
        /// Transcribes audio with the WhisperManager.
        /// </summary>
        /// <param name="audioData">Audio samples to transcribe</param>
        /// <param name="sampleRate">Sample rate of the audio (Hz)</param>
        /// <returns>The Whisper result, or null when Whisper could not transcribe</returns>
        public Task<WhisperResult> TranscribeAsync(float[] audioData, int sampleRate)
        {
            if (_whisperManager == null)
                throw new InvalidOperationException("SpeechToTextService was created without a WhisperManager.");

            return _whisperManager.GetTextAsync(audioData, sampleRate, 1);
        }

        /// <summary>
        /// Removes annotations such as [MUSIC] or (inaudible), characters other than
        /// letters, digits and basic punctuation, and extra spaces.
        /// </summary>
        /// <param name="text">Text from Whisper</param>
        /// <returns>The cleaned text (empty for null or empty input)</returns>
        public string CleanTranscriptionText(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;

            string cleaned = Regex.Replace(text, @"(\[.*?\]|\(.*?\))", "", RegexOptions.Singleline);
            cleaned = Regex.Replace(cleaned, @"[^a-zA-Z0-9\s\.,!?'-]", "");
            cleaned = Regex.Replace(cleaned, @"\s+", " ").Trim();

            if (text != cleaned)
            {
                LoreMindLogger.LogDebug(LogCategory.SpeechToText,
                    $"Cleaned transcription from: '{LoreMindLogger.Content(text)}' to: '{LoreMindLogger.Content(cleaned)}'");
            }
            return cleaned;
        }

        /// <summary>
        /// Checks that audio is loud enough and not mostly silence before transcribing it.
        /// </summary>
        /// <param name="audioData">Audio samples to check</param>
        /// <param name="minAmplitudeThreshold">Amplitude above which a sample counts as non-silent (0.0-1.0)</param>
        /// <param name="significantAmplitudeThreshold">Peak amplitude required for speech (0.0-1.0)</param>
        /// <param name="minPercentageNonZero">Minimum fraction of non-silent samples (0.0-1.0)</param>
        /// <returns>True when the audio is worth transcribing</returns>
        public bool ValidateAudio(float[] audioData, float minAmplitudeThreshold, float significantAmplitudeThreshold, float minPercentageNonZero)
        {
            if (audioData == null || audioData.Length == 0)
            {
                LoreMindLogger.LogError(LogCategory.SpeechToText, "Received null or empty audio data");
                return false;
            }

            float peak = 0;
            int nonZeroSamples = 0;

            for (int i = 0; i < audioData.Length; i++)
            {
                float abs = Mathf.Abs(audioData[i]);
                peak = Mathf.Max(peak, abs);
                if (abs > minAmplitudeThreshold) nonZeroSamples++;
            }

            float percentageNonZero = (float)nonZeroSamples / audioData.Length;
            if (peak < significantAmplitudeThreshold || percentageNonZero < minPercentageNonZero)
            {
                LoreMindLogger.LogDebug(LogCategory.SpeechToText, "Audio validation failed - too quiet or mostly silence");
                return false;
            }
            return true;
        }

        /// <summary>
        /// Scales the audio so its loudest sample is at 95% of full scale. The array is
        /// changed in place and returned.
        /// </summary>
        /// <param name="audioData">Audio samples to normalize</param>
        /// <param name="cancellationToken">Cancels the work</param>
        /// <param name="minAmplitudeThreshold">Not used</param>
        /// <returns>The normalized audio</returns>
        public Task<float[]> NormalizeAudioAsync(float[] audioData, CancellationToken cancellationToken, float minAmplitudeThreshold)
        {
            return Task.Run(() =>
            {
                if (audioData == null || audioData.Length == 0)
                {
                    LoreMindLogger.LogError(LogCategory.SpeechToText, "Received empty audio data for normalization");
                    return audioData;
                }

                float maxVal = 0f;
                for (int i = 0; i < audioData.Length; i++)
                {
                    maxVal = Mathf.Max(maxVal, Mathf.Abs(audioData[i]));
                }

                if (maxVal > 0)
                {
                    float scaleFactor = 0.95f / maxVal;
                    for (int i = 0; i < audioData.Length; i++)
                    {
                        audioData[i] *= scaleFactor;
                    }
                }

                return audioData;
            }, cancellationToken);
        }
    }
}
#endif
