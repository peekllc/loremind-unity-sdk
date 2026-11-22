using UnityEngine;
using System;
using System.Collections;
using System.Threading;
using System.Threading.Tasks;
using Peek.LoreMind.Audio;
using Peek.LoreMind.Core;

namespace Peek.LoreMind
{
    /// <summary>
    /// Audio provider selection for MicrophoneInputHandler.
    /// </summary>
    public enum AudioProviderType
    {
        /// <summary>
        /// Use Unity's built-in Microphone API (the default). Compiled only in voice projects
        /// (whisper.unity installed, or the LOREMIND_MICROPHONE scripting define), and never
        /// on WebGL.
        /// </summary>
        UnityMicrophone,

        /// <summary>
        /// Reserved for a Dissonance VoIP integration. Not supported in this version:
        /// selecting it logs an error. Use <see cref="CustomComponent"/> to feed audio
        /// from another source.
        /// </summary>
        Dissonance,

        /// <summary>
        /// Use a custom AudioProviderComponent implementation.
        /// </summary>
        CustomComponent
    }

    /// <summary>
    /// Low-level microphone input handler for LoreMind voice capture.
    /// This component handles audio capture from various providers (Unity Microphone or a custom AudioProviderComponent).
    ///
    /// For most use cases, use LoreMindVoiceInput which provides a higher-level interface.
    /// This component is a dependency of SpeechCaptureController and LoreMindVoiceInput.
    ///
    /// The UnityMicrophone provider is compiled only for voice projects (whisper.unity
    /// installed, or the LOREMIND_MICROPHONE scripting define), so text-only games never
    /// reference the Microphone class or request microphone permission. It is also
    /// unavailable on WebGL; use AudioProviderType.CustomComponent with a
    /// browser-MediaRecorder-based implementation if you need voice input on the web.
    ///
    /// On Android and iOS the microphone permission is requested just before the
    /// microphone first starts. If the player denies it, voice input stays off and
    /// <see cref="OnMicrophonePermissionDenied"/> fires; it starts automatically when the
    /// app regains focus with the permission granted (for example after the player
    /// enabled it in the system settings), or when you call <see cref="RetryMicrophone"/>.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    [AddComponentMenu("LoreMind/Voice/Microphone Input Handler (Advanced)")]
    public class MicrophoneInputHandler : MonoBehaviour
    {
        /// <summary>
        /// True when this build includes Unity's Microphone capture (voice projects).
        /// </summary>
        public static bool UnityMicrophoneAvailable =>
#if !UNITY_WEBGL && (LOREMIND_WHISPER || LOREMIND_MICROPHONE)
            true;
#else
            false;
#endif

        [Header("Audio Source")]
        [Tooltip("Which audio provider to use for voice input")]
        [SerializeField] private AudioProviderType providerType = AudioProviderType.UnityMicrophone;

        [Tooltip("Custom audio provider component (only used when Provider Type is CustomComponent)")]
        [SerializeField] private AudioProviderComponent customProviderComponent;

        [Tooltip("Fill audio settings still at their built-in defaults from LoreMind Project Settings " +
                 "(sample rate, max recording length, monitoring, debug GUI, microphone device). " +
                 "Turn off to use exactly the values on this component.")]
        [SerializeField] private bool applyProjectDefaults = true;

        [Header("Processing Options")]
        [Tooltip("Enable built-in audio buffer for speech processing. Disable if you're handling the audio yourself.")]
        [HideInInspector]
        [SerializeField] private bool useInternalBuffer = true;

        [Tooltip("Raise events with captured audio data. Enable this for custom audio processing.")]
        [HideInInspector]
        [SerializeField] private bool raiseAudioEvents = true;

        [Header("Monitoring Settings")]
        [Tooltip("Enable real-time audio monitoring through speakers/headphones.")]
        [SerializeField] private bool enableMonitoring;

        [Tooltip("Audio source used for monitoring. Must be assigned before enabling monitoring.")]
        [SerializeField] private AudioSource monitorOutput;

        [Tooltip("Display an overlay showing real-time audio levels and detection status.")]
        [SerializeField] private bool showDebugGUI;

        [Tooltip("Volume level for monitored audio playback.")]
        [SerializeField, Range(0f, 1f)] private float monitorVolume = 1f;

        [Header("Voice Detection Settings")]
        [Tooltip("Volume level (in dB) that triggers voice detection start. Higher values mean less sensitive.")]
        [HideInInspector]
        [SerializeField, Range(-60f, 0f)] private float startThresholdDB = -20f;

        [Tooltip("Volume level (in dB) that triggers voice detection end. Should be lower than start threshold.")]
        [HideInInspector]
        [SerializeField, Range(-60f, 0f)] private float endThresholdDB = -30f;

        [Tooltip("Time (in seconds) the system takes to respond to volume increases.")]
        [HideInInspector]
        [SerializeField, Range(0.01f, 0.5f)] private float attackTime = 0.05f;

        [Tooltip("Time (in seconds) the system takes to respond to volume decreases.")]
        [HideInInspector]
        [SerializeField, Range(0.1f, 1.0f)] private float releaseTime = 0.3f;

        [Tooltip("Time (in seconds) of silence needed before ending voice detection.")]
        [HideInInspector]
        [SerializeField, Range(0.5f, 2.0f)] private float minSilenceDuration = 0.8f;

        [Header("Amplitude Thresholds")]
        [Tooltip("Minimum volume required to be considered above background noise.")]
        [HideInInspector]
        [SerializeField, Range(0.001f, 0.01f)] private float minAmplitudeThreshold = 0.002f;

        [Tooltip("Volume threshold for valid speech detection. Must be higher than minimum amplitude.")]
        [HideInInspector]
        [SerializeField, Range(0.01f, 0.5f)] private float significantAmplitudeThreshold = 0.05f;

        [Tooltip("Minimum percentage of audio samples that must be above noise floor.")]
        [HideInInspector]
        [SerializeField, Range(0f, 0.5f)] private float minPercentageNonZero = 0.05f;

        [Header("Dynamic Noise Settings")]
        [Tooltip("How often (in seconds) to update the background noise level measurement.")]
        [HideInInspector]
        [SerializeField, Range(0.5f, 5.0f)] private float noiseFloorUpdateTime = 1.0f;

        [Tooltip("Additional volume (in dB) above noise floor needed for voice detection.")]
        [HideInInspector]
        [SerializeField, Range(1f, 10f)] private float noiseMarginDB = 3f;

        [Tooltip("Duration (in seconds) of each voice analysis window.")]
        [HideInInspector]
        [SerializeField, Range(0.01f, 0.5f)] private float analysisWindowSize = 0.05f;

        [Tooltip("Minimum dB threshold for noise floor updates. Audio quieter than this is ignored as extreme silence.")]
        [SerializeField, Range(-80f, -40f)] private float noiseFloorMinDB = -60f;

        [Tooltip("Smoothing factor for noise floor tracking (0.0-1.0). Higher values = faster adaptation to changing background noise.")]
        [SerializeField, Range(0.1f, 1.0f)] private float noiseFloorSmoothingFactor = 0.3f;

        [Header("Audio Settings")]
        [Tooltip("Microphone device to use for input. Leave empty to use system default.")]
        [SerializeField] private string preferredMicrophoneDevice = "";

        [Tooltip("Audio sample rate in Hz. Higher values mean better quality but more processing.")]
        [HideInInspector]
        [SerializeField] private int sampleRate = 16000;

        [Tooltip("Maximum length (in seconds) of a single voice recording.")]
        [HideInInspector]
        [SerializeField] private int maxRecordingSeconds = 30;

        [Header("Noise Gate (Optional)")]
        [Tooltip("Enable noise gate to filter out background noise below threshold.")]
        [HideInInspector]
        [SerializeField] private bool enableNoiseGate = false;

        [Tooltip("Amplitude threshold for noise gate. Samples below this are zeroed out.")]
        [HideInInspector]
        [SerializeField, Range(0.0001f, 0.01f)] private float noiseGateThreshold = 0.001f;

        [Header("Voice Activation Mode")]
        [Tooltip("If true, disables automatic recording on voice detection. Use push-to-talk via LoreMindVoiceInput instead.")]
        [SerializeField] private bool pushToTalkMode = true;

        // Speech-To-Text configuration now lives in LoreMindProjectSettings
        // Access via: Window > LoreMind > Control Panel > Speech-To-Text tab

        /// <summary>
        /// Current audio level in decibels. Negative values where 0 dB is maximum and -60 dB is near silence.
        /// </summary>
        public float CurrentDB => _analysisService?.CurrentDB ?? 0f;

        /// <summary>
        /// Estimated ambient noise floor level in decibels. Automatically adapts to background noise over time.
        /// </summary>
        public float NoiseFloorDB => _analysisService?.NoiseFloorDB ?? -50f;

        /// <summary>
        /// Whether voice activity is currently detected based on amplitude and threshold checks.
        /// </summary>
        public bool IsVoiceDetected => _analysisService?.IsVoiceDetected ?? false;

        /// <summary>
        /// Whether the service is currently processing audio for speech-to-text transcription.
        /// </summary>
        public bool IsProcessing => _analysisService?.IsProcessing ?? false;

        // Events for voice capture - using backing events to handle initialization timing
        private event EventHandler<AudioCaptureEventArgs> _onVoiceCaptureStarted;
        private event EventHandler<AudioCaptureEventArgs> _onVoiceCaptureStopped;
        private event EventHandler<AudioCaptureEventArgs> _onVoiceCaptureData;
        private event EventHandler<string> _onTranscriptionCompleted;

        public event EventHandler<AudioCaptureEventArgs> OnVoiceCaptureStarted
        {
            add { _onVoiceCaptureStarted += value; }
            remove { _onVoiceCaptureStarted -= value; }
        }

        public event EventHandler<AudioCaptureEventArgs> OnVoiceCaptureStopped
        {
            add { _onVoiceCaptureStopped += value; }
            remove { _onVoiceCaptureStopped -= value; }
        }

        public event EventHandler<AudioCaptureEventArgs> OnVoiceCaptureData
        {
            add { _onVoiceCaptureData += value; }
            remove { _onVoiceCaptureData -= value; }
        }

        public event EventHandler<string> OnTranscriptionCompleted
        {
            add { _onTranscriptionCompleted += value; }
            remove { _onTranscriptionCompleted -= value; }
        }

        /// <summary>
        /// Fired when the player denies microphone permission (Android, iOS). Voice input
        /// stays off until the permission is granted; show the player how to enable it.
        /// </summary>
        public event Action OnMicrophonePermissionDenied;

        /// <summary>
        /// True once the audio provider is capturing and being analyzed.
        /// </summary>
        public bool IsMicrophoneReady => _isRunning;

        /// <summary>
        /// True after the player denied microphone permission, until it is granted
        /// (see <see cref="RetryMicrophone"/>).
        /// </summary>
        public bool IsMicrophonePermissionDenied => _waitingForPermission;

        // Managers / Services
        private IAudioProvider                _audioProvider;
        private Services.AudioAnalysisService _analysisService;
        private Services.ISpeechToTextProvider _speechToTextService;
        #if UNITY_EDITOR
        private Services.DebugGUIService      _debugGuiService;
        #endif

        private CancellationTokenSource _cts;
        private Coroutine _startRoutine;      // InitializeAsync while it runs

        // Monitoring state (inlined from MonitorService)
        private bool _isMonitoring = false;

        // Lifecycle state
        private bool _hasStarted;             // Start() has run
        private bool _isRunning;              // provider started and analysis running
        private bool _isStarting;             // InitializeAsync in progress
        private bool _waitingForPermission;   // the player denied the microphone; retry on focus
        private bool _audioBufferReady;
        private bool _voiceOffQuietly;        // no microphone in this build and speech-to-text is off

        private void Awake()
        {
            if (applyProjectDefaults)
            {
                ApplyProjectDefaults();
            }
            LoadMicrophonePreference();
            ValidateSettings();
            InitializeServices();
        }

        /// <summary>
        /// Apply project-wide default settings from LoreMindProjectSettings to the
        /// settings still at their built-in defaults. Runs in the Editor and in builds
        /// alike (the settings asset is included in builds), so both behave the same.
        /// </summary>
        private void ApplyProjectDefaults()
        {
            var settings = LoreMindProjectSettings.Instance;
            if (settings == null) return;

            // Audio provider (UnityMicrophone is the hardcoded default)
            if (providerType == AudioProviderType.UnityMicrophone)
            {
                providerType = settings.defaultAudioProvider;
            }

            // Sample rate (16000 is the hardcoded default)
            if (sampleRate == 16000)
            {
                sampleRate = settings.defaultSampleRate;
            }

            // Max recording duration (30 is the hardcoded default)
            if (maxRecordingSeconds == 30)
            {
                maxRecordingSeconds = settings.defaultMaxRecordingSeconds;
            }

            // Monitoring (false is the hardcoded default)
            if (enableMonitoring == false)
            {
                enableMonitoring = settings.enableMonitoringByDefault;
            }

            // Debug GUI (false is the hardcoded default)
            if (showDebugGUI == false)
            {
                showDebugGUI = settings.showDebugGUIByDefault;
            }

            // Use project default microphone if no preference is set
            if (string.IsNullOrEmpty(preferredMicrophoneDevice) && !string.IsNullOrEmpty(settings.defaultMicrophoneDevice))
            {
                preferredMicrophoneDevice = settings.defaultMicrophoneDevice;
            }
        }

        private void ValidateSettings()
        {
            // STT validation removed - handled in project settings

            // If we're not using internal buffer, force event raising on
            if (!useInternalBuffer)
            {
                raiseAudioEvents = true;
            }
        }

        private void LoadMicrophonePreference()
        {
            string savedDevice = PlayerPrefs.GetString("LoreMind_MicrophoneDevice", "");
            if (!string.IsNullOrEmpty(savedDevice))
            {
                preferredMicrophoneDevice = savedDevice;
                LoreMindLogger.LogDeviceChange($"MicrophoneInputHandler: Loaded saved microphone device: '{savedDevice}'");
            }
        }

        private IAudioProvider CreateAudioProvider()
        {
            _voiceOffQuietly = false;

            // Factory pattern: Create appropriate audio provider based on selected type
            switch (providerType)
            {
                case AudioProviderType.UnityMicrophone:
                    // Default provider - Unity's built-in Microphone API. Compiled only for
                    // voice projects and never on WebGL (see UnityMicrophoneProvider.cs).
#if !UNITY_WEBGL && (LOREMIND_WHISPER || LOREMIND_MICROPHONE)
                    LoreMindLogger.LogInitialization(LogCategory.Audio, "MicrophoneInputHandler: Using Unity Microphone provider");
                    return new UnityMicrophoneProvider();
#elif UNITY_WEBGL
                    _voiceOffQuietly = ReportMicrophoneUnavailable(
                        "UnityMicrophone provider is not available on WebGL. Use AudioProviderType.CustomComponent with a browser-based implementation.",
                        IsSpeechToTextEnabled(), this);
                    return null;
#else
                    _voiceOffQuietly = ReportMicrophoneUnavailable(
                        "Microphone capture is not compiled into this project. Install the whisper.unity " +
                        "package for voice input (the LOREMIND_WHISPER define is added automatically), or add the LOREMIND_MICROPHONE " +
                        "scripting define if you capture the microphone for your own speech-to-text.",
                        IsSpeechToTextEnabled(), this);
                    return null;
#endif

                case AudioProviderType.Dissonance:
                    LoreMindLogger.LogError(LogCategory.Audio,
                        "MicrophoneInputHandler: The Dissonance provider is not supported in this version of LoreMind. " +
                        "Use AudioProviderType.CustomComponent to feed audio from Dissonance or another source.");
                    return null;

                case AudioProviderType.CustomComponent:
                    // Extensibility hook - allows users to implement custom audio sources (e.g., FMOD, Wwise)
                    if (customProviderComponent != null)
                    {
                        LoreMindLogger.LogInitialization(LogCategory.Audio, $"MicrophoneInputHandler: Using custom provider component: {customProviderComponent.GetType().Name}");
                        return customProviderComponent.CreateProvider(sampleRate, maxRecordingSeconds);
                    }
                    else
                    {
                        LoreMindLogger.LogError(LogCategory.Audio, "MicrophoneInputHandler: Custom provider component not assigned!");
                        return null;
                    }

                default:
                    // Fallback for invalid enum values
                    LoreMindLogger.LogError(LogCategory.Audio, $"MicrophoneInputHandler: Unknown provider type: {providerType}");
                    return null;
            }
        }

        private void InitializeServices()
        {
            _cts = new CancellationTokenSource();

            // Create audio provider based on selection
            _audioProvider = CreateAudioProvider();

            if (_audioProvider == null)
            {
                // A text-only project with speech-to-text off (for example the example
                // scene's voice objects) is not an error: voice input is simply off.
                if (!_voiceOffQuietly)
                {
                    LoreMindLogger.LogError(LogCategory.Audio,
                        "MicrophoneInputHandler: No audio provider available. Voice input is disabled on this component.", this);
                }
                enabled = false;
                return;
            }

            // Set preferred microphone device if using Unity Microphone provider
            if (providerType == AudioProviderType.UnityMicrophone && !string.IsNullOrEmpty(preferredMicrophoneDevice))
            {
                _audioProvider.SetDevice(preferredMicrophoneDevice);
            }

            // Get STT configuration from project settings
            var settings = LoreMindProjectSettings.Instance;
            if (settings != null && settings.enableSTT)
            {
                _speechToTextService = settings.CreateSTTProvider();
                if (_speechToTextService == null)
                {
                    LoreMindLogger.LogError(LogCategory.SpeechToText, "Failed to create STT provider. Check configuration in LoreMind Control Panel > Speech-To-Text tab.", this);
                }
                else
                {
                    // Initialize the provider asynchronously
                    InitializeSTTProviderAsync();
                }
            }

            _analysisService = new Services.AudioAnalysisService(
                sttService: _speechToTextService
            );

            // Wire up event forwarding from analysis service to our public events
            _analysisService.OnVoiceCaptureStarted += (sender, e) => _onVoiceCaptureStarted?.Invoke(sender, e);
            _analysisService.OnVoiceCaptureStopped += (sender, e) => _onVoiceCaptureStopped?.Invoke(sender, e);
            _analysisService.OnVoiceCaptureData += (sender, e) => _onVoiceCaptureData?.Invoke(sender, e);
            _analysisService.OnTranscriptionCompleted += (sender, e) => _onTranscriptionCompleted?.Invoke(sender, e);

            #if UNITY_EDITOR
            _debugGuiService = new Services.DebugGUIService();
            _debugGuiService.InitializeDebugTextures();
            #endif

            ConfigureAnalysisService();
            _analysisService.SetCancellationToken(_cts);
        }

        private void ConfigureAnalysisService()
        {
            // Get STT enabled status from project settings
            var settings = LoreMindProjectSettings.Instance;
            bool sttEnabled = settings != null && settings.enableSTT;

            _analysisService.Configure(
                startThresholdDB,
                endThresholdDB,
                attackTime,
                releaseTime,
                minSilenceDuration,
                minAmplitudeThreshold,
                significantAmplitudeThreshold,
                minPercentageNonZero,
                noiseFloorUpdateTime,
                noiseMarginDB,
                analysisWindowSize,
                sampleRate,
                maxRecordingSeconds,
                sttEnabled,
                raiseAudioEvents,
                useInternalBuffer,
                enableNoiseGate,
                noiseGateThreshold,
                noiseFloorMinDB,
                noiseFloorSmoothingFactor,
                pushToTalkMode
            );
        }

        private void Start()
        {
            StartMicrophone();
        }

        private void OnEnable()
        {
            // Restart capture after OnDisable stopped it (Start handles the first run)
            if (_hasStarted && !_isRunning && !_isStarting)
            {
                StartMicrophone();
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            // The player may have granted the microphone in the system settings. Only
            // restart when it is now granted: asking again on every focus would show the
            // dialog after a denial (a second denial is final on Android 11+) and, on iOS,
            // report the denial on every focus. Asking again is RetryMicrophone()'s job.
            // https://docs.unity3d.com/ScriptReference/MonoBehaviour.OnApplicationFocus.html
            if (ShouldRestartOnFocus(hasFocus, _waitingForPermission, isActiveAndEnabled, _isStarting,
                    IsMicrophonePermissionGranted()))
            {
                StartMicrophone();
            }
        }

        /// <summary>
        /// Reports that the Unity microphone cannot be used in this build (not compiled
        /// in, or WebGL). With speech-to-text off in the project settings nobody asked for
        /// voice input, so it is one warning (shown at the Warnings log level) and the
        /// component switches itself off; with speech-to-text on it is an error.
        /// Returns true when the component should be disabled quietly.
        /// </summary>
        internal static bool ReportMicrophoneUnavailable(string reason, bool sttEnabled, UnityEngine.Object context)
        {
            if (!sttEnabled)
            {
                LoreMindLogger.LogWarning(LogCategory.Audio,
                    "MicrophoneInputHandler: " + reason + " Speech-to-text is off, so this component is disabled.", context);
                return true;
            }

            LoreMindLogger.LogError(LogCategory.Audio, "MicrophoneInputHandler: " + reason, context);
            return false;
        }

        private static bool IsSpeechToTextEnabled()
        {
            var settings = LoreMindProjectSettings.Instance;
            return settings != null && settings.enableSTT;
        }

        /// <summary>The OnApplicationFocus decision.</summary>
        internal static bool ShouldRestartOnFocus(bool hasFocus, bool waitingForPermission, bool activeAndEnabled,
            bool starting, bool permissionGranted)
        {
            return hasFocus && waitingForPermission && activeAndEnabled && !starting && permissionGranted;
        }

        private bool IsMicrophonePermissionGranted()
        {
#if !UNITY_WEBGL && (LOREMIND_WHISPER || LOREMIND_MICROPHONE)
            if (_audioProvider is UnityMicrophoneProvider)
                return MicrophonePermission.IsGranted;
#endif
            return true;
        }

        /// <summary>
        /// Tries again to start the microphone, for example after explaining to the
        /// player why voice input needs it. Asks for permission again where the
        /// platform allows it.
        /// </summary>
        public void RetryMicrophone()
        {
            if (isActiveAndEnabled && !_isRunning && !_isStarting)
            {
                StartMicrophone();
            }
        }

        private void StartMicrophone()
        {
            _hasStarted = true;
            if (_audioProvider == null)
                return;
            _startRoutine = StartCoroutine(InitializeAsync());
        }

        private IEnumerator InitializeAsync()
        {
            _isStarting = true;
            try
            {
                // Ask for the microphone just before using it (Android, iOS)
                bool granted = true;
                yield return RequestMicrophonePermission(result => granted = result);

                // Disabling a MonoBehaviour does not stop its coroutines (only deactivating
                // the GameObject or destroying it does), so stop here if this component was
                // disabled while the permission dialog was showing. StopMicrophone() also
                // stops this coroutine; this check covers a disable between frames.
                // https://docs.unity3d.com/Manual/Coroutines.html
                if (!isActiveAndEnabled)
                    yield break;

                _waitingForPermission = !granted;
                if (!granted)
                {
                    LoreMindLogger.LogWarning(LogCategory.Audio,
                        "MicrophoneInputHandler: Microphone permission was denied. Voice input stays off until it is granted.", this);
                    try
                    {
                        OnMicrophonePermissionDenied?.Invoke();
                    }
                    catch (Exception ex)
                    {
                        Debug.LogException(ex, this);
                    }
                    yield break;
                }

                // Initialize and start audio provider
                if (!_audioProvider.Initialize(sampleRate, maxRecordingSeconds))
                {
                    LoreMindLogger.LogError(LogCategory.Audio, "Failed to initialize audio provider", this);
                    StopMicrophone();
                    yield break;
                }

                if (!_audioProvider.Start())
                {
                    LoreMindLogger.LogError(LogCategory.Audio, "Failed to start audio provider", this);
                    StopMicrophone();
                    yield break;
                }

                if (useInternalBuffer && !_audioBufferReady)
                {
                    // Initialize audio buffer on a background thread
                    var bufferTask = _analysisService.InitializeAudioBufferAsync(SampleRate, maxRecordingSeconds);
                    while (!bufferTask.IsCompleted)
                    {
                        yield return null;
                    }

                    if (!isActiveAndEnabled)
                    {
                        StopMicrophone();
                        yield break;
                    }

                    if (bufferTask.IsFaulted)
                    {
                        LoreMindLogger.LogError(LogCategory.Audio, $"Failed to initialize audio buffer: {bufferTask.Exception?.GetBaseException().Message}", this);
                        StopMicrophone();
                        yield break;
                    }
                    _audioBufferReady = true;
                }

                _analysisService.StartAnalysis(_audioProvider, this);
                _isRunning = true;

                if (enableMonitoring)
                {
                    StartMonitoring();
                }
            }
            finally
            {
                _isStarting = false;
                _startRoutine = null;
            }
        }

        /// <summary>
        /// Asks for microphone permission when this handler records through Unity's
        /// Microphone class. Custom providers handle their own permissions.
        /// </summary>
        private IEnumerator RequestMicrophonePermission(Action<bool> onResult)
        {
#if !UNITY_WEBGL && (LOREMIND_WHISPER || LOREMIND_MICROPHONE)
            if (_audioProvider is UnityMicrophoneProvider)
            {
                yield return MicrophonePermission.Request(onResult);
                yield break;
            }
#endif
            onResult(true);
            yield break;
        }

        /// <summary>
        /// Stops capture and analysis but keeps the provider so capture can start again.
        /// </summary>
        private void StopMicrophone()
        {
            // Disabling this component does not stop coroutines, so a start still
            // waiting for the permission dialog is stopped here; otherwise it would
            // start the microphone while disabled, and enabling again would start a
            // second one. https://docs.unity3d.com/ScriptReference/MonoBehaviour.StopCoroutine.html
            if (_startRoutine != null)
            {
                StopCoroutine(_startRoutine);
                _startRoutine = null;
            }

            StopMonitoring();
            _analysisService?.StopAnalysis(this);
            _audioProvider?.Stop();
            _isRunning = false;
            // A coroutine stopped with StopCoroutine does not run its finally block
            _isStarting = false;
        }

        private void OnValidate()
        {
            if (enableMonitoring && monitorOutput == null)
            {
                enableMonitoring = false;
                LoreMindLogger.LogWarning(LogCategory.Audio, "Monitoring cannot be enabled without assigning an Audio Source for monitoring.", this);
            }

            // If internal buffer is disabled, force event raising on
            if (!useInternalBuffer && !raiseAudioEvents)
            {
                raiseAudioEvents = true;
                LoreMindLogger.LogWarning(LogCategory.Audio, "Forcing audio events on because internal buffer is disabled.", this);
            }
        }

        /// <summary>
        /// Get all available microphone devices for user selection.
        /// Use this to populate dropdowns in settings menus.
        /// </summary>
        /// <returns>Array of available microphone device names</returns>
        public string[] GetAvailableDevices()
        {
            return _audioProvider?.GetAvailableDevices() ?? new string[0];
        }

        /// <summary>
        /// Set the microphone device to use for input.
        /// Note: Cannot change device while recording. Stop first if needed.
        /// </summary>
        /// <param name="deviceName">Name of the microphone device</param>
        /// <returns>True if device was set successfully</returns>
        public bool SetMicrophoneDevice(string deviceName)
        {
            if (_audioProvider == null)
            {
                LoreMindLogger.LogWarning(LogCategory.Audio, "MicrophoneInputHandler: Audio provider not initialized");
                return false;
            }

            bool success = _audioProvider.SetDevice(deviceName);
            if (success)
            {
                preferredMicrophoneDevice = deviceName;

                // Save to PlayerPrefs so preference persists
                PlayerPrefs.SetString("LoreMind_MicrophoneDevice", deviceName);
                PlayerPrefs.Save();

                LoreMindLogger.LogDeviceChange($"MicrophoneInputHandler: Microphone device set to '{deviceName}'");
            }

            return success;
        }

        /// <summary>
        /// Get the currently selected microphone device name.
        /// </summary>
        /// <returns>Current microphone device name, or preferred device if not initialized</returns>
        public string GetCurrentDevice()
        {
            return _audioProvider?.GetCurrentDevice() ?? preferredMicrophoneDevice;
        }

        /// <summary>
        /// Get the current STT provider for manual transcription.
        /// Returns null if STT is not enabled in project settings.
        /// </summary>
        public Services.ISpeechToTextProvider GetSTTProvider()
        {
            return _speechToTextService;
        }

        /// <summary>
        /// The sample rate of the audio being captured: the microphone clip's real
        /// frequency once it runs (a device may not support the configured rate),
        /// otherwise the configured rate.
        /// https://docs.unity3d.com/ScriptReference/AudioClip-frequency.html
        /// </summary>
        public int SampleRate
        {
            get
            {
                var clip = _audioProvider?.AudioClip;
                return clip != null && clip.frequency > 0 ? clip.frequency : sampleRate;
            }
        }

        private void OnGUI()
        {
            #if UNITY_EDITOR
            if (!showDebugGUI) return;

            _debugGuiService.DrawDebugGUI(
                ref _analysisService,
                ref showDebugGUI,
                ref monitorVolume,
                ref startThresholdDB,
                ref endThresholdDB,
                ref attackTime,
                ref releaseTime,
                ref noiseMarginDB,
                ref enableMonitoring,
                this
            );
            #endif
        }

        private async void InitializeSTTProviderAsync()
        {
            if (_speechToTextService == null)
                return;

            LoreMindLogger.LogInitialization(LogCategory.SpeechToText, $"Initializing STT provider: {_speechToTextService.ProviderName}");

            bool success = await _speechToTextService.InitializeAsync();
            if (!success)
            {
                // Kept, not dropped: a provider can become ready later (for example a
                // WhisperManager in a scene loaded additively); a transcription that still
                // cannot run then fails with a clear error.
                LoreMindLogger.LogWarning(LogCategory.SpeechToText,
                    $"STT provider not ready yet: {_speechToTextService?.ProviderName}. It will try again when transcribing.", this);
            }
            else
            {
                LoreMindLogger.LogInitialization(LogCategory.SpeechToText, $"STT provider initialized successfully: {_speechToTextService.ProviderName}");
            }
        }

        private void OnDestroy()
        {
            StopMicrophone();
            _audioProvider?.Dispose();
            _audioProvider = null;
            _speechToTextService?.Dispose();
            _speechToTextService = null;

            if (_cts != null)
            {
                _cts.Cancel();
                _cts.Dispose();
                _cts = null;
            }

            #if UNITY_EDITOR
            _debugGuiService?.CleanupDebugTexture();
            #endif
        }

        private void OnDisable()
        {
            // Release the microphone while disabled; OnEnable starts it again
            StopMicrophone();
        }

        /// <summary>
        /// Start monitoring microphone audio through the monitor output AudioSource.
        /// </summary>
        private void StartMonitoring()
        {
            if (_isMonitoring)
            {
                LoreMindLogger.LogWarning(LogCategory.Audio, "Audio monitoring is already active");
                return;
            }

            // Validate required components
            if (monitorOutput == null || _audioProvider?.AudioClip == null)
            {
                LoreMindLogger.LogError(LogCategory.Audio, "Cannot start monitoring - AudioSource or AudioClip is null");
                return;
            }

            monitorOutput.clip = _audioProvider.AudioClip;
            monitorOutput.loop = true;
            monitorOutput.volume = Mathf.Clamp01(monitorVolume);
            monitorOutput.Play();

            _isMonitoring = true;
            LoreMindLogger.LogDebug(LogCategory.Audio, "Started audio monitoring");
        }

        /// <summary>
        /// Stop monitoring microphone audio.
        /// </summary>
        private void StopMonitoring()
        {
            if (!_isMonitoring)
            {
                return;
            }

            if (monitorOutput != null)
            {
                monitorOutput.Stop();
                monitorOutput.clip = null;
            }

            _isMonitoring = false;
            LoreMindLogger.LogDebug(LogCategory.Audio, "Stopped audio monitoring");
        }

    }
}
