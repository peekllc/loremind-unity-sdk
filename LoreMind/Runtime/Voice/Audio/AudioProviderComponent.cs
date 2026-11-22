using UnityEngine;

namespace Peek.LoreMind.Audio
{
    /// <summary>
    /// Base class for custom audio provider components.
    /// Allows users to create custom provider implementations that can be assigned in the inspector.
    /// </summary>
    public abstract class AudioProviderComponent : MonoBehaviour
    {
        /// <summary>
        /// Create and return the audio provider instance.
        /// Called by MicrophoneInputHandler during initialization.
        /// </summary>
        /// <param name="sampleRate">Desired sample rate for audio capture</param>
        /// <param name="lengthSeconds">Maximum recording length in seconds</param>
        /// <returns>Configured IAudioProvider instance</returns>
        public abstract IAudioProvider CreateProvider(int sampleRate, int lengthSeconds);
    }
}
