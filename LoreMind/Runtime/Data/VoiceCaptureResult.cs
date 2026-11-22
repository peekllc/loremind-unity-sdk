using System;

namespace Peek.LoreMind.Data
{
    /// <summary>
    /// Contains the result of a voice capture session.
    /// Returned via OnCaptureComplete event when capture stops.
    /// </summary>
    [Serializable]
    public class VoiceCaptureResult
    {
        /// <summary>
        /// Raw audio samples as float array (range -1.0 to 1.0).
        /// </summary>
        public float[] AudioData { get; }

        /// <summary>
        /// Sample rate of the captured audio in Hz (e.g., 16000, 44100).
        /// </summary>
        public int SampleRate { get; }

        /// <summary>
        /// Number of audio channels (1 = mono, 2 = stereo).
        /// </summary>
        public int Channels { get; }

        /// <summary>
        /// Duration of the captured audio in seconds.
        /// </summary>
        public float Duration { get; }

        /// <summary>
        /// Peak audio level in decibels during the capture.
        /// </summary>
        public float PeakDB { get; }

        /// <summary>
        /// Average audio level in decibels during the capture.
        /// </summary>
        public float AverageDB { get; }

        /// <summary>
        /// Creates a new VoiceCaptureResult with the specified audio data.
        /// </summary>
        public VoiceCaptureResult(float[] audioData, int sampleRate, int channels, float peakDB, float averageDB)
        {
            AudioData = audioData ?? Array.Empty<float>();
            SampleRate = sampleRate;
            Channels = channels;
            Duration = audioData != null && sampleRate > 0
                ? (float)audioData.Length / sampleRate / channels
                : 0f;
            PeakDB = peakDB;
            AverageDB = averageDB;
        }

        /// <summary>
        /// Returns true if the capture contains valid audio data.
        /// </summary>
        public bool HasAudio => AudioData != null && AudioData.Length > 0;
    }
}
