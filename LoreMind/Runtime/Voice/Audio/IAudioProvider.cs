using UnityEngine;

namespace Peek.LoreMind.Audio
{
    /// <summary>
    /// Interface for audio input providers.
    /// Allows LoreMind to work with different audio sources (Unity Microphone or custom sources).
    /// </summary>
    public interface IAudioProvider
    {
        /// <summary>
        /// Name of the audio provider for debugging/logging.
        /// </summary>
        string ProviderName { get; }

        /// <summary>
        /// The audio device name being used (may be null for some providers).
        /// </summary>
        string DeviceName { get; }

        /// <summary>
        /// The AudioClip containing the audio stream.
        /// </summary>
        AudioClip AudioClip { get; }

        /// <summary>
        /// Sample rate of the audio in Hz.
        /// </summary>
        int SampleRate { get; }

        /// <summary>
        /// Number of audio channels (1 = mono, 2 = stereo).
        /// </summary>
        int Channels { get; }

        /// <summary>
        /// Is the audio provider currently active and providing audio?
        /// </summary>
        bool IsActive { get; }

        /// <summary>
        /// Initialize the audio provider with the specified configuration.
        /// </summary>
        /// <param name="sampleRate">Desired sample rate in Hz (may be ignored by some providers)</param>
        /// <param name="lengthSeconds">Length of the audio buffer in seconds</param>
        /// <returns>True if initialization succeeded</returns>
        bool Initialize(int sampleRate, int lengthSeconds);

        /// <summary>
        /// Start providing audio.
        /// </summary>
        /// <returns>True if started successfully</returns>
        bool Start();

        /// <summary>
        /// Stop providing audio.
        /// </summary>
        void Stop();

        /// <summary>
        /// Get the current read position in the audio stream.
        /// Used to track where we've read up to in the circular audio buffer.
        /// </summary>
        /// <returns>Current position in samples</returns>
        int GetCurrentPosition();

        /// <summary>
        /// Read audio samples from the provider.
        /// </summary>
        /// <param name="samples">Array to write samples into</param>
        /// <param name="offsetSamples">Offset in the audio stream to start reading from</param>
        /// <returns>True if samples were read successfully</returns>
        bool GetAudioData(float[] samples, int offsetSamples);

        /// <summary>
        /// Clean up resources when the provider is no longer needed.
        /// </summary>
        void Dispose();

        /// <summary>
        /// Get all available audio input devices.
        /// </summary>
        /// <returns>Array of device names, or empty array if not supported</returns>
        string[] GetAvailableDevices();

        /// <summary>
        /// Set the audio input device to use.
        /// </summary>
        /// <param name="deviceName">Name of the device to use</param>
        /// <returns>True if device was set successfully, false if device not found or not supported</returns>
        bool SetDevice(string deviceName);

        /// <summary>
        /// Get the currently selected audio input device.
        /// </summary>
        /// <returns>Current device name, or null if no device selected</returns>
        string GetCurrentDevice();
    }
}
