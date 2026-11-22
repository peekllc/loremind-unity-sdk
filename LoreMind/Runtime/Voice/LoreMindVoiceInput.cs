using UnityEngine;
using UnityEngine.Events;
using System;
using System.Threading.Tasks;
using Peek.LoreMind.Core;
using Peek.LoreMind.Data;

namespace Peek.LoreMind.Voice
{
    /// <summary>
    /// Optional voice input component for LoreMind.
    /// Captures speech and transcribes it via Whisper (local STT).
    ///
    /// This component is OPTIONAL - LoreMindNPC works without it.
    /// Use this only if your game requires voice input from players.
    ///
    /// Usage:
    /// 1. Add this component to a GameObject
    /// 2. Configure push-to-talk key or call StartCapture()/StopCapture() manually
    /// 3. Wire OnTranscription to LoreMindNPC.Respond() in the inspector
    ///    OR handle the event in code
    ///
    /// Every finished capture ends in exactly one of: OnTranscription (text recognized),
    /// OnError (nothing recognized, or speech-to-text failed), or nothing at all for
    /// recordings shorter than the minimum duration (accidental taps). Voice input is
    /// ready for the next capture in every case. A capture that cannot start (speech-to-text
    /// off, microphone permission denied, or the microphone not running yet) raises OnError
    /// instead of recording nothing. After this component is disabled or destroyed, a
    /// transcription still in progress delivers nothing.
    ///
    /// Requires: whisper.unity package (install via UPM; LOREMIND_WHISPER define is added automatically)
    /// </summary>
    [AddComponentMenu("LoreMind/Voice/Voice Input")]
    [HelpURL("https://peekgames.dev/docs/loremind-unity-sdk/voice-input")]
    [RequireComponent(typeof(MicrophoneInputHandler))]
    [RequireComponent(typeof(SpeechCaptureController))]
    public class LoreMindVoiceInput : MonoBehaviour
    {
        #region Inspector Fields

        [Header("Capture Mode")]
        [Tooltip("If true, use push-to-talk. If false, call StartCapture()/StopCapture() manually.")]
        [SerializeField]
        private bool _pushToTalk = true;

        [Tooltip("Key to hold for push-to-talk capture")]
        [SerializeField]
        private KeyCode _pushToTalkKey = KeyCode.V;

        [Tooltip("Maximum recording duration in seconds")]
        [SerializeField]
        [Range(1f, 30f)]
        private float _maxRecordingSeconds = 10f;

        [Tooltip("Minimum recording duration to process (filters accidental taps)")]
        [SerializeField]
        [Range(0.1f, 2f)]
        private float _minRecordingSeconds = 0.3f;

        [Header("Auto-Response (Optional)")]
        [Tooltip("Automatically send transcription to this LoreMindNPC")]
        [SerializeField]
        private LoreMindNPC _targetNPC;

        [Tooltip("Minimum text length to send to NPC (filters noise)")]
        [SerializeField]
        [Range(1, 20)]
        private int _minimumTextLength = 3;

        [Header("Events")]
        [Tooltip("Fired when voice capture starts")]
        [SerializeField]
        private UnityEvent _onCaptureStarted = new UnityEvent();

        [Tooltip("Fired when voice capture stops")]
        [SerializeField]
        private UnityEvent _onCaptureStopped = new UnityEvent();

        [Tooltip("Fired when transcription completes successfully")]
        [SerializeField]
        private UnityEvent<string> _onTranscription = new UnityEvent<string>();

        [Tooltip("Fired when an error occurs")]
        [SerializeField]
        private UnityEvent<string> _onError = new UnityEvent<string>();

        #endregion

        #region Public Properties

        /// <summary>
        /// Is audio currently being captured?
        /// </summary>
        public bool IsCapturing => _speechCapture?.IsCapturing ?? false;

        /// <summary>
        /// Duration of current capture in seconds.
        /// </summary>
        public float CaptureDuration => _speechCapture?.CaptureDuration ?? 0f;

        /// <summary>
        /// Is transcription currently in progress?
        /// </summary>
        public bool IsTranscribing => _flow != null && _flow.IsTranscribing;

        /// <summary>
        /// Last transcribed text.
        /// </summary>
        public string LastTranscription => _flow?.LastTranscription;

        /// <summary>
        /// Push-to-talk mode enabled.
        /// </summary>
        public bool PushToTalk
        {
            get => _pushToTalk;
            set => _pushToTalk = value;
        }

        /// <summary>
        /// Push-to-talk key.
        /// </summary>
        public KeyCode PushToTalkKey
        {
            get => _pushToTalkKey;
            set => _pushToTalkKey = value;
        }

        /// <summary>
        /// Target NPC for auto-response.
        /// </summary>
        public LoreMindNPC TargetNPC
        {
            get => _targetNPC;
            set => _targetNPC = value;
        }

        /// <summary>
        /// Event fired when capture starts.
        /// </summary>
        public UnityEvent OnCaptureStarted => _onCaptureStarted;

        /// <summary>
        /// Event fired when capture stops.
        /// </summary>
        public UnityEvent OnCaptureStopped => _onCaptureStopped;

        /// <summary>
        /// Event fired when transcription completes.
        /// </summary>
        public UnityEvent<string> OnTranscription => _onTranscription;

        /// <summary>
        /// Event fired on error.
        /// </summary>
        public UnityEvent<string> OnError => _onError;

        #endregion

        #region Private Fields

        private MicrophoneInputHandler _inputHandler;
        private SpeechCaptureController _speechCapture;
        private VoiceTranscriptionFlow _flow;
        private TaskCompletionSource<string> _pendingCapture;
#if ENABLE_LEGACY_INPUT_MANAGER
        private bool _wasKeyDown;
#endif

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            Initialize(TranscribeCaptureAsync);
        }

        /// <summary>
        /// Finds the sibling components and builds the transcription flow. Called from
        /// Awake; tests call it directly with a fake transcriber (Unity does not run
        /// Awake in Edit Mode).
        /// </summary>
        internal void Initialize(Func<VoiceCaptureResult, Task<string>> transcribe)
        {
            _inputHandler = GetComponent<MicrophoneInputHandler>();
            _speechCapture = GetComponent<SpeechCaptureController>();

            _flow = new VoiceTranscriptionFlow(transcribe);
            _flow.Transcribed += HandleTranscribed;
            _flow.Error += HandleTranscriptionError;

            // Subscribed for the component's whole life (not only while enabled): a
            // capture cancelled by the SpeechCaptureController itself, for example when
            // only that component is disabled, must still release a waiting
            // CaptureAndTranscribeAsync.
            _speechCapture.OnCaptureCancelled -= HandleCaptureCancelled;
            _speechCapture.OnCaptureCancelled += HandleCaptureCancelled;
        }

        private void OnDestroy()
        {
            if (_speechCapture != null)
                _speechCapture.OnCaptureCancelled -= HandleCaptureCancelled;
        }

        private void OnEnable()
        {
            _speechCapture.OnCaptureComplete.AddListener(HandleCaptureComplete);
        }

        private void OnDisable()
        {
            _speechCapture.OnCaptureComplete.RemoveListener(HandleCaptureComplete);

            // Discard a capture still open when disabled (it is not transcribed)
            if (IsCapturing)
            {
                _speechCapture.CancelCapture();
            }

            // The capture will not be transcribed: release a waiting CaptureAndTranscribeAsync
            ReleasePendingCapture();
        }

        private void Update()
        {
            if (!_pushToTalk)
            {
                // Captures started with StartCapture() also stop at the maximum duration
                if (IsCapturing && CaptureDuration >= _maxRecordingSeconds)
                {
                    LoreMindLogger.LogDebug(LogCategory.Voice, $"[LoreMindVoiceInput] Max duration reached ({_maxRecordingSeconds}s)");
                    StopCapture();
                }
                return;
            }

#if ENABLE_LEGACY_INPUT_MANAGER
            // KeyCode-based push-to-talk relies on the legacy Input Manager.
            bool keyDown = Input.GetKey(_pushToTalkKey);

            // Key pressed - start capture
            if (keyDown && !_wasKeyDown && !IsCapturing && !IsTranscribing)
            {
                StartCapture();
            }
            // Key released - stop capture
            else if (!keyDown && _wasKeyDown && IsCapturing)
            {
                StopCapture();
            }
            // Max duration reached
            else if (IsCapturing && CaptureDuration >= _maxRecordingSeconds)
            {
                LoreMindLogger.LogDebug(LogCategory.Voice, $"[LoreMindVoiceInput] Max duration reached ({_maxRecordingSeconds}s)");
                StopCapture();
            }

            _wasKeyDown = keyDown;
#else
            // Active Input Handling = "Input System Package (New)" only — the legacy
            // Input Manager is unavailable, so KeyCode-based push-to-talk can't run.
            // Drive capture from your own InputAction handlers by calling
            // StartCapture() / StopCapture() directly. Max-duration enforcement still
            // applies to captures started that way.
            if (IsCapturing && CaptureDuration >= _maxRecordingSeconds)
            {
                LoreMindLogger.LogDebug(LogCategory.Voice, $"[LoreMindVoiceInput] Max duration reached ({_maxRecordingSeconds}s)");
                StopCapture();
            }
#endif
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Start capturing voice input.
        /// Call StopCapture() when done.
        /// </summary>
        public void StartCapture()
        {
            if (IsCapturing)
            {
                LoreMindLogger.LogWarning(LogCategory.Voice, "[LoreMindVoiceInput] Already capturing");
                return;
            }

            if (IsTranscribing)
            {
                LoreMindLogger.LogWarning(LogCategory.Voice, "[LoreMindVoiceInput] Cannot start capture while transcribing");
                return;
            }

            // Speech-to-text enabled, and the microphone actually running (permission
            // granted, provider started); otherwise the capture would end silently empty
            var settings = LoreMindProjectSettings.Instance;
            string error = StartCaptureProblem(
                settings != null && settings.enableSTT,
                _inputHandler != null && _inputHandler.IsMicrophoneReady,
                _inputHandler != null && _inputHandler.IsMicrophonePermissionDenied);
            if (error != null)
            {
                LoreMindLogger.LogError(LogCategory.Voice, $"[LoreMindVoiceInput] {error}");
                _onError?.Invoke(error);
                return;
            }

            _speechCapture.StartCapture();
            _onCaptureStarted?.Invoke();

            LoreMindLogger.LogDebug(LogCategory.Voice, "[LoreMindVoiceInput] Capture started");
        }

        /// <summary>
        /// Stop capturing and transcribe the audio.
        /// </summary>
        public void StopCapture()
        {
            if (!IsCapturing)
                return;

            _speechCapture.StopCapture();
            _onCaptureStopped?.Invoke();

            LoreMindLogger.LogDebug(LogCategory.Voice, $"[LoreMindVoiceInput] Capture stopped ({CaptureDuration:F2}s)");
        }

        /// <summary>
        /// Capture audio and transcribe in one call.
        /// Returns the text recognized from this capture only.
        /// </summary>
        /// <param name="durationSeconds">How long to capture (uses push-to-talk key if 0)</param>
        /// <returns>Transcribed text, or null when nothing was recognized or capture failed</returns>
        public async Task<string> CaptureAndTranscribeAsync(float durationSeconds = 0f)
        {
            if (IsCapturing || IsTranscribing || _pendingCapture != null)
            {
                LoreMindLogger.LogWarning(LogCategory.Voice, "[LoreMindVoiceInput] Already capturing or transcribing");
                return null;
            }

            var pending = BeginPendingCapture();

            StartCapture();
            if (!IsCapturing)
            {
                // StartCapture refused (for example speech-to-text disabled) and raised OnError
                _pendingCapture = null;
                return null;
            }

            if (durationSeconds > 0)
            {
                // Frame-based wait (no Task.Delay), so it also works on platforms without threads
                float stopAt = Time.unscaledTime + durationSeconds;
                while (IsCapturing && Time.unscaledTime < stopAt)
                {
                    await Task.Yield();
                }
                StopCapture();
            }

            // The capture's own outcome completes the task (push-to-talk release,
            // max duration, or the stop above)
            string text = await pending;
            return text;
        }

        /// <summary>
        /// Registers the task the next finished capture resolves (with its text, or null).
        /// </summary>
        internal Task<string> BeginPendingCapture()
        {
            var pending = new TaskCompletionSource<string>();
            _pendingCapture = pending;
            return pending.Task;
        }

        /// <summary>
        /// Cancel the current capture without transcribing. A waiting
        /// <see cref="CaptureAndTranscribeAsync"/> returns null.
        /// </summary>
        public void CancelCapture()
        {
            if (IsCapturing)
            {
                // Discards the audio: OnCaptureComplete is not raised, so nothing is
                // transcribed. OnCaptureCancelled runs HandleCaptureCancelled.
                _speechCapture.CancelCapture();
                LoreMindLogger.LogDebug(LogCategory.Voice, "[LoreMindVoiceInput] Capture cancelled");
            }

            ReleasePendingCapture();
        }

        #endregion

        #region Private Methods

        /// <summary>
        /// Why a capture cannot start now, or null when it can. A capture that cannot
        /// record would otherwise end silently with no audio, so the player gets OnError.
        /// </summary>
        internal static string StartCaptureProblem(bool sttEnabled, bool microphoneReady, bool permissionDenied)
        {
            if (!sttEnabled)
                return "Speech-to-text not enabled. Enable in Window > LoreMind > Control Panel > Voice tab.";
            if (permissionDenied)
                return "Microphone permission was denied. Allow microphone access in the device settings to use voice input.";
            if (!microphoneReady)
                return "The microphone is not running (it may still be starting, or no microphone is available). Try again in a moment.";
            return null;
        }

        /// <summary>
        /// True while this component may still deliver results: not destroyed, enabled
        /// and on an active GameObject. (Not isActiveAndEnabled, which also requires
        /// OnEnable to have run.)
        /// </summary>
        private bool IsAlive => this != null && enabled && gameObject.activeInHierarchy;

        /// <summary>
        /// The capture was discarded (CancelCapture here, or the SpeechCaptureController
        /// cancelled it, for example because it was disabled): it ends without a
        /// transcription, and a waiting CaptureAndTranscribeAsync returns null.
        /// </summary>
        private void HandleCaptureCancelled()
        {
            ReleasePendingCapture();

            if (IsAlive)
                _onCaptureStopped?.Invoke();
        }

        /// <summary>Resolves a waiting CaptureAndTranscribeAsync with null.</summary>
        private void ReleasePendingCapture()
        {
            var pending = _pendingCapture;
            _pendingCapture = null;
            pending?.TrySetResult(null);
        }

        private async void HandleCaptureComplete(VoiceCaptureResult capture)
        {
            // The flow never throws and always clears IsTranscribing, so this async void
            // cannot leave voice input stuck.
            await HandleCaptureCompleteAsync(capture);
        }

        internal async Task HandleCaptureCompleteAsync(VoiceCaptureResult capture)
        {
            // Taken before awaiting: the flow raises OnError / OnTranscription while it
            // runs, and a handler may start the next capture (and register its own
            // pending task), which this capture must not resolve.
            var pending = _pendingCapture;
            _pendingCapture = null;

            _flow.MinRecordingSeconds = _minRecordingSeconds;
            _flow.MinimumTextLength = _minimumTextLength;

            var (_, text) = await _flow.HandleCaptureAsync(capture);

            // Disabled or destroyed while transcribing: the result is dropped
            pending?.TrySetResult(IsAlive ? text : null);
        }

        /// <summary>
        /// Transcribes one capture with the configured speech-to-text provider.
        /// Throws when there is no provider, so the player sees a clear error.
        /// </summary>
        private Task<string> TranscribeCaptureAsync(VoiceCaptureResult capture)
        {
            return _speechCapture.TranscribeOrThrowAsync(capture.AudioData, capture.SampleRate);
        }

        private void HandleTranscribed(string text)
        {
            // Transcription finished after this component was disabled or destroyed:
            // the player has moved on, so nothing is delivered or sent to the NPC.
            if (!IsAlive)
                return;

            _onTranscription?.Invoke(text);

            // Auto-respond to NPC if configured
            if (_targetNPC != null)
            {
                _targetNPC.Respond(text);
            }
        }

        private void HandleTranscriptionError(string message)
        {
            if (!IsAlive)
                return;

            _onError?.Invoke(message);
        }

        #endregion
    }
}
