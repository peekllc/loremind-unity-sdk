using System;

namespace Peek.LoreMind
{
    /// <summary>
    /// Audio passed to MicrophoneInputHandler's capture events.
    /// </summary>
    public class AudioCaptureEventArgs : EventArgs
    {
        /// <summary>
        /// The samples. For OnVoiceCaptureData this is the analysis buffer, which is
        /// reused for the next window to avoid a garbage allocation every frame: it is
        /// valid only during the event. A listener that keeps the audio must copy it
        /// (see <see cref="CopyAudioData"/>).
        /// </summary>
        public float[] AudioData { get; private set; }

        /// <summary>Sample rate of <see cref="AudioData"/> in Hz (the microphone's real rate).</summary>
        public int SampleRate { get; private set; }
        public float DecibelLevel { get; private set; }
        public float NoiseFloor { get; private set; }
        public bool IsVoiceDetected { get; private set; }

        public AudioCaptureEventArgs(float[] audioData, int sampleRate, float decibelLevel, float noiseFloor, bool isVoiceDetected)
        {
            AudioData = audioData;
            SampleRate = sampleRate;
            DecibelLevel = decibelLevel;
            NoiseFloor = noiseFloor;
            IsVoiceDetected = isVoiceDetected;
        }

        /// <summary>
        /// A copy of <see cref="AudioData"/> that stays valid after the event, or null
        /// when there is no audio.
        /// </summary>
        public float[] CopyAudioData()
        {
            return AudioData == null ? null : (float[])AudioData.Clone();
        }
    }
}
