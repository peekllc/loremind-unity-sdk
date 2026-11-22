// The only SDK code that touches UnityEngine.Microphone. Unity adds the Android
// RECORD_AUDIO permission (and needs an iOS microphone usage description) when a
// game uses the Microphone class, so this file compiles only for voice projects:
// - LOREMIND_WHISPER: set automatically (asmdef Version Define) when the
//   whisper.unity package is installed, which voice input needs for speech-to-text;
// - LOREMIND_MICROPHONE: an opt-in Scripting Define for projects that capture the
//   microphone without Whisper (for example their own speech-to-text).
// Text-only games compile a placeholder with the same name instead, which never
// touches the Microphone class, so they get no microphone permission.
// https://docs.unity3d.com/Manual/android-permissions-in-unity.html
// https://docs.unity3d.com/Manual/class-AssemblyDefinitionImporter.html (Version Defines)
// It is also excluded from WebGL builds: UnityEngine.Microphone is not available there.
#if !UNITY_WEBGL && (LOREMIND_WHISPER || LOREMIND_MICROPHONE)
using UnityEngine;
using System;
using Peek.LoreMind.Core;

namespace Peek.LoreMind.Audio
{
    /// <summary>
    /// Audio provider that uses Unity's built-in Microphone API.
    /// This is the default provider for LoreMind.
    /// </summary>
    public class UnityMicrophoneProvider : IAudioProvider
    {
        private AudioClip _microphoneClip;
        private string _microphoneDevice;
        private string _selectedDevice; // Preferred device (may be unavailable)
        private int _sampleRate;
        private int _lengthSeconds;
        private bool _isActive;

        /// <summary>
        /// Event fired when the active microphone device changes.
        /// </summary>
        public event Action<string> OnDeviceChanged;

        public string ProviderName => "Unity Microphone";
        public string DeviceName => _microphoneDevice;
        public AudioClip AudioClip => _microphoneClip;
        public int SampleRate => _sampleRate;
        public int Channels => _microphoneClip != null ? _microphoneClip.channels : 1;
        public bool IsActive => _isActive;

        /// <summary>
        /// Initialize the Unity microphone with the specified configuration.
        /// </summary>
        public bool Initialize(int sampleRate, int lengthSeconds)
        {
            _sampleRate = sampleRate;
            _lengthSeconds = lengthSeconds;

            try
            {
                // Check for available microphones
                if (Microphone.devices.Length == 0)
                {
                    LoreMindLogger.LogError(LogCategory.Audio, "UnityMicrophoneProvider: No microphone detected!");
                    return false;
                }

                // Try to use selected device, fallback to first available
                if (!string.IsNullOrEmpty(_selectedDevice))
                {
                    bool deviceFound = false;
                    foreach (var device in Microphone.devices)
                    {
                        if (device == _selectedDevice)
                        {
                            deviceFound = true;
                            break;
                        }
                    }

                    if (deviceFound)
                    {
                        _microphoneDevice = _selectedDevice;
                        LoreMindLogger.LogInitialization(LogCategory.Audio, $"UnityMicrophoneProvider: Initialized with selected device '{_microphoneDevice}'");
                    }
                    else
                    {
                        // Fallback to first device
                        _microphoneDevice = Microphone.devices[0];
                        LoreMindLogger.LogDeviceChange($"UnityMicrophoneProvider: Selected device '{_selectedDevice}' not found, falling back to '{_microphoneDevice}'");

                        // Update selected device to match actual device
                        _selectedDevice = _microphoneDevice;
                        OnDeviceChanged?.Invoke(_microphoneDevice);
                    }
                }
                else
                {
                    // No device selected, use first available
                    _microphoneDevice = Microphone.devices[0];
                    _selectedDevice = _microphoneDevice;
                    LoreMindLogger.LogInitialization(LogCategory.Audio, $"UnityMicrophoneProvider: Initialized with default device '{_microphoneDevice}'");
                }

                return true;
            }
            catch (Exception e)
            {
                LoreMindLogger.LogError(LogCategory.Audio, $"UnityMicrophoneProvider: Error during initialization: {e.Message}");
                return false;
            }
        }

        /// <summary>
        /// Start recording from the microphone.
        /// </summary>
        public bool Start()
        {
            if (string.IsNullOrEmpty(_microphoneDevice))
            {
                LoreMindLogger.LogError(LogCategory.Audio, "UnityMicrophoneProvider: Cannot start - not initialized!");
                return false;
            }

            if (_isActive)
            {
                LoreMindLogger.LogWarning(LogCategory.Audio, "UnityMicrophoneProvider: Already active!");
                return true;
            }

            try
            {
                // Start recording (looping, specified length, at specified sample rate)
                _microphoneClip = Microphone.Start(_microphoneDevice, true, _lengthSeconds, _sampleRate);

                if (_microphoneClip == null)
                {
                    LoreMindLogger.LogError(LogCategory.Audio, "UnityMicrophoneProvider: Failed to start microphone recording!");
                    return false;
                }

                _isActive = true;
                LoreMindLogger.LogDebug(LogCategory.Audio, $"UnityMicrophoneProvider: Started recording from '{_microphoneDevice}' at {_sampleRate}Hz");

                return true;
            }
            catch (Exception e)
            {
                LoreMindLogger.LogError(LogCategory.Audio, $"UnityMicrophoneProvider: Error starting recording: {e.Message}");
                return false;
            }
        }

        /// <summary>
        /// Stop recording from the microphone.
        /// </summary>
        public void Stop()
        {
            if (!_isActive)
            {
                return;
            }

            try
            {
                if (!string.IsNullOrEmpty(_microphoneDevice) && Microphone.IsRecording(_microphoneDevice))
                {
                    Microphone.End(_microphoneDevice);
                    LoreMindLogger.LogDebug(LogCategory.Audio, $"UnityMicrophoneProvider: Stopped recording from '{_microphoneDevice}'");
                }

                _isActive = false;
            }
            catch (Exception e)
            {
                LoreMindLogger.LogError(LogCategory.Audio, $"UnityMicrophoneProvider: Error stopping recording: {e.Message}");
            }
        }

        /// <summary>
        /// Get the current read position in the microphone stream.
        /// </summary>
        public int GetCurrentPosition()
        {
            if (!_isActive || string.IsNullOrEmpty(_microphoneDevice))
            {
                return 0;
            }

            return Microphone.GetPosition(_microphoneDevice);
        }

        /// <summary>
        /// Read audio samples from the microphone clip.
        /// </summary>
        public bool GetAudioData(float[] samples, int offsetSamples)
        {
            if (_microphoneClip == null)
            {
                LoreMindLogger.LogWarning(LogCategory.Audio, "UnityMicrophoneProvider: Cannot get audio data - no clip available!");
                return false;
            }

            try
            {
                return _microphoneClip.GetData(samples, offsetSamples);
            }
            catch (Exception e)
            {
                LoreMindLogger.LogError(LogCategory.Audio, $"UnityMicrophoneProvider: Error reading audio data: {e.Message}");
                return false;
            }
        }

        /// <summary>
        /// Get all available microphone devices.
        /// </summary>
        public string[] GetAvailableDevices()
        {
            return Microphone.devices;
        }

        /// <summary>
        /// Set the microphone device to use.
        /// Must be called before Initialize() or after Stop() to take effect.
        /// </summary>
        public bool SetDevice(string deviceName)
        {
            if (string.IsNullOrEmpty(deviceName))
            {
                LoreMindLogger.LogWarning(LogCategory.Audio, "UnityMicrophoneProvider: Cannot set empty device name");
                return false;
            }

            // Check if device exists
            bool deviceExists = false;
            foreach (var device in Microphone.devices)
            {
                if (device == deviceName)
                {
                    deviceExists = true;
                    break;
                }
            }

            if (!deviceExists)
            {
                LoreMindLogger.LogWarning(LogCategory.Audio, $"UnityMicrophoneProvider: Device '{deviceName}' not found in available devices");
                return false;
            }

            // Can't change device while recording
            if (_isActive)
            {
                LoreMindLogger.LogWarning(LogCategory.Audio, "UnityMicrophoneProvider: Cannot change device while recording. Call Stop() first.");
                return false;
            }

            _selectedDevice = deviceName;
            _microphoneDevice = deviceName;

            LoreMindLogger.LogDeviceChange($"UnityMicrophoneProvider: Device set to '{deviceName}'");
            OnDeviceChanged?.Invoke(deviceName);

            return true;
        }

        /// <summary>
        /// Get the currently selected microphone device.
        /// </summary>
        public string GetCurrentDevice()
        {
            return _microphoneDevice;
        }

        /// <summary>
        /// Clean up resources.
        /// </summary>
        public void Dispose()
        {
            Stop();
            _microphoneClip = null;
            _microphoneDevice = null;
        }
    }
}
#else
using System;
using UnityEngine;
using Peek.LoreMind.Core;

namespace Peek.LoreMind.Audio
{
    /// <summary>
    /// Placeholder used when microphone capture is not compiled into this project
    /// (no whisper.unity package and no LOREMIND_MICROPHONE scripting define, or WebGL).
    /// It never records: <see cref="Initialize"/> and <see cref="Start"/> return false.
    /// </summary>
    public class UnityMicrophoneProvider : IAudioProvider
    {
        internal const string NotCompiledMessage =
            "Microphone capture is not compiled into this project. Install the whisper.unity package for voice input, " +
            "or add the LOREMIND_MICROPHONE scripting define if you capture the microphone for your own speech-to-text.";

        /// <summary>
        /// Event fired when the active microphone device changes (never fired here).
        /// </summary>
        public event Action<string> OnDeviceChanged { add { } remove { } }

        public string ProviderName => "Unity Microphone";
        public string DeviceName => null;
        public AudioClip AudioClip => null;
        public int SampleRate => 0;
        public int Channels => 1;
        public bool IsActive => false;

        public bool Initialize(int sampleRate, int lengthSeconds)
        {
            LoreMindLogger.LogError(LogCategory.Audio, "[UnityMicrophoneProvider] " + NotCompiledMessage);
            return false;
        }

        public bool Start() => false;
        public void Stop() { }
        public int GetCurrentPosition() => 0;
        public bool GetAudioData(float[] samples, int offsetSamples) => false;
        public string[] GetAvailableDevices() => new string[0];
        public bool SetDevice(string deviceName) => false;
        public string GetCurrentDevice() => null;
        public void Dispose() { }
    }
}
#endif
