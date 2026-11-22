using System;
using System.IO;
using UnityEngine;
using Peek.LoreMind.Core;

namespace Peek.LoreMind.Services
{
    /// <summary>
    /// Utility class for converting Unity AudioClip data to various formats.
    /// </summary>
    public static class AudioConverter
    {
        /// <summary>
        /// Converts float[] audio samples to WAV format (PCM 16-bit).
        /// </summary>
        /// <param name="audioData">Raw audio samples from Unity</param>
        /// <param name="sampleRate">Sample rate (e.g., 16000)</param>
        /// <param name="channels">Number of channels (1 = mono, 2 = stereo)</param>
        /// <returns>Byte array containing complete WAV file</returns>
        public static byte[] ToWav(float[] audioData, int sampleRate, int channels)
        {
            if (audioData == null)
                throw new ArgumentNullException(nameof(audioData));
            if (sampleRate <= 0)
                throw new ArgumentException("Sample rate must be positive", nameof(sampleRate));
            if (channels < 1)
                throw new ArgumentException("Channels must be at least 1", nameof(channels));

            using (var memoryStream = new MemoryStream())
            using (var writer = new BinaryWriter(memoryStream))
            {
                // WAV header
                writer.Write(new char[4] { 'R', 'I', 'F', 'F' });
                writer.Write(0); // Placeholder for file size
                writer.Write(new char[4] { 'W', 'A', 'V', 'E' });

                // Format chunk
                writer.Write(new char[4] { 'f', 'm', 't', ' ' });
                writer.Write(16); // Chunk size
                writer.Write((ushort)1); // Audio format (1 = PCM)
                writer.Write((ushort)channels);
                writer.Write(sampleRate);
                writer.Write(sampleRate * channels * 2); // Byte rate
                writer.Write((ushort)(channels * 2)); // Block align
                writer.Write((ushort)16); // Bits per sample

                // Data chunk
                writer.Write(new char[4] { 'd', 'a', 't', 'a' });
                writer.Write(audioData.Length * 2);

                // Convert float samples to 16-bit PCM
                foreach (float sample in audioData)
                {
                    short pcmSample = (short)(Mathf.Clamp(sample, -1f, 1f) * short.MaxValue);
                    writer.Write(pcmSample);
                }

                // Update file size in header
                long fileSize = memoryStream.Length;
                writer.Seek(4, SeekOrigin.Begin);
                writer.Write((int)(fileSize - 8));

                return memoryStream.ToArray();
            }
        }

        /// <summary>
        /// Converts stereo audio to mono by averaging channels.
        /// </summary>
        public static float[] StereoToMono(float[] stereoData)
        {
            if (stereoData == null)
                throw new ArgumentNullException(nameof(stereoData));

            if (stereoData.Length % 2 != 0)
            {
                LoreMindLogger.LogWarning(LogCategory.Audio, "AudioConverter: Stereo data length is not even. Truncating.");
            }

            int monoLength = stereoData.Length / 2;
            float[] monoData = new float[monoLength];

            for (int i = 0; i < monoLength; i++)
            {
                monoData[i] = (stereoData[i * 2] + stereoData[i * 2 + 1]) / 2f;
            }

            return monoData;
        }

        /// <summary>
        /// Resamples audio to target sample rate (simple linear interpolation).
        /// For production, consider using a proper resampling library.
        /// </summary>
        public static float[] Resample(float[] audioData, int fromRate, int toRate)
        {
            if (audioData == null)
                throw new ArgumentNullException(nameof(audioData));
            if (fromRate <= 0)
                throw new ArgumentException("Source sample rate must be positive", nameof(fromRate));
            if (toRate <= 0)
                throw new ArgumentException("Target sample rate must be positive", nameof(toRate));

            if (fromRate == toRate)
                return audioData;

            float ratio = (float)fromRate / toRate;
            int newLength = (int)(audioData.Length / ratio);
            float[] resampled = new float[newLength];

            for (int i = 0; i < newLength; i++)
            {
                float srcIndex = i * ratio;
                int index1 = (int)srcIndex;
                int index2 = Mathf.Min(index1 + 1, audioData.Length - 1);
                float frac = srcIndex - index1;

                resampled[i] = Mathf.Lerp(audioData[index1], audioData[index2], frac);
            }

            return resampled;
        }
    }
}
