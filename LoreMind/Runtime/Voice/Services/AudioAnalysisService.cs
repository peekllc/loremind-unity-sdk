using UnityEngine;
using System.Collections;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using System;
using Peek.LoreMind.Data;
using Peek.LoreMind.Audio;
using Peek.LoreMind.Core;

namespace Peek.LoreMind.Services
{
    /// <summary>
    /// Handles the audio analysis, thresholds, and hooking into speech-to-text if needed.
    /// </summary>
    public class AudioAnalysisService
    {
        private float _startThresholdDB;
        private float _endThresholdDB;
        private float _attackTime;
        private float _releaseTime;
        private float _minSilenceDuration;
        private float _minAmplitudeThreshold;
        private float _significantAmplitudeThreshold;
        private float _minPercentageNonZero;
        private float _noiseFloorUpdateTime;
        private float _noiseMarginDB;
        private float _analysisWindowSize;
        private int   _sampleRate;
        private int   _maxRecordingSeconds;
        private bool  _speechToTextEnabled;
        private bool  _enableNoiseGate;
        private float _noiseGateThreshold;
        private float _noiseFloorMinDB;
        private float _noiseFloorSmoothingFactor;
        private bool  _disableAutoVADRecording;

        private ISpeechToTextProvider _sttService;

        private float _currentDB;
        private float _peakDB;
        private float _noiseFloorDB = -50f;
        private float _currentEnvelope;
        private bool  _isActive;
        private bool  _isProcessing;
        private bool  _isVoiceDetected;

        private float _lastActiveTime;
        private CancellationTokenSource _cts;

        private CircularBuffer _audioBuffer;
        private Coroutine _analysisCoroutine;
        private Coroutine _noiseFloorCoroutine;
        private readonly object _audioLock = new object();

        private bool _raiseEvents = true;
        private bool _useInternalBuffer = true;

        /// <summary>
        /// Current audio level in decibels (dB). Negative values where 0 dB is maximum and -60 dB is near silence.
        /// </summary>
        public float CurrentDB => _currentDB;

        /// <summary>
        /// Estimated ambient noise floor level in decibels. Automatically adapts to background noise over time.
        /// </summary>
        public float NoiseFloorDB => _noiseFloorDB;

        /// <summary>
        /// Whether voice activity is currently detected based on amplitude and threshold checks.
        /// </summary>
        public bool IsVoiceDetected => _isVoiceDetected;

        /// <summary>
        /// Whether the service is currently processing audio for speech-to-text transcription.
        /// </summary>
        public bool IsProcessing => _isProcessing;

        // Add these to AudioAnalysisService class:
        public event EventHandler<AudioCaptureEventArgs> OnVoiceCaptureStarted;
        public event EventHandler<AudioCaptureEventArgs> OnVoiceCaptureStopped;
        public event EventHandler<AudioCaptureEventArgs> OnVoiceCaptureData;  // For continuous data during capture

        public event EventHandler<string> OnTranscriptionCompleted;  // For speech-to-text results

        public AudioAnalysisService(ISpeechToTextProvider sttService)
        {
            _sttService = sttService;
        }

        /// <summary>
        /// Configures the audio analysis service with detection thresholds and processing parameters.
        /// Called by MicrophoneInputHandler to apply updated settings.
        /// </summary>
        /// <param name="startThresholdDB">Decibel threshold to start voice detection (-60 to -20 dB typical)</param>
        /// <param name="endThresholdDB">Decibel threshold to end voice detection, must be lower than startThresholdDB</param>
        /// <param name="attackTime">Time constant for envelope follower when signal increases (seconds)</param>
        /// <param name="releaseTime">Time constant for envelope follower when signal decreases (seconds)</param>
        /// <param name="minSilenceDuration">Minimum silence duration before stopping recording (seconds)</param>
        /// <param name="minAmplitudeThreshold">Minimum amplitude (0.0-1.0) to consider as non-silence</param>
        /// <param name="significantAmplitudeThreshold">Amplitude threshold (0.0-1.0) for significant voice activity</param>
        /// <param name="minPercentageNonZero">Minimum percentage (0.0-1.0) of non-zero samples required for valid audio</param>
        /// <param name="noiseFloorUpdateTime">How often to update noise floor estimation (seconds)</param>
        /// <param name="noiseMarginDB">Decibels above noise floor required to trigger detection (3-10 dB typical)</param>
        /// <param name="analysisWindowSize">Size of analysis window for processing (seconds)</param>
        /// <param name="sampleRate">Audio sample rate in Hz (e.g., 16000, 44100, 48000)</param>
        /// <param name="maxRecordingSeconds">Maximum recording duration for internal buffer (seconds)</param>
        /// <param name="speechToTextEnabled">Whether to enable speech-to-text transcription after voice capture</param>
        /// <param name="raiseEvents">Whether to raise voice capture events for external listeners</param>
        /// <param name="useInternalBuffer">Whether to use internal audio buffering for recording</param>
        /// <param name="enableNoiseGate">Whether to apply noise gate filtering to audio samples</param>
        /// <param name="noiseGateThreshold">Amplitude threshold for noise gate (0.0-1.0), samples below are zeroed</param>
        /// <param name="noiseFloorMinDB">Minimum dB threshold for noise floor updates (-80 to -40 dB typical)</param>
        /// <param name="noiseFloorSmoothingFactor">Smoothing factor for noise floor tracking (0.1-1.0), higher = faster adaptation</param>
        /// <param name="disableAutoVADRecording">If true, disables automatic recording on voice detection (push-to-talk mode)</param>
        public void Configure(
            float startThresholdDB,
            float endThresholdDB,
            float attackTime,
            float releaseTime,
            float minSilenceDuration,
            float minAmplitudeThreshold,
            float significantAmplitudeThreshold,
            float minPercentageNonZero,
            float noiseFloorUpdateTime,
            float noiseMarginDB,
            float analysisWindowSize,
            int   sampleRate,
            int   maxRecordingSeconds,
            bool  speechToTextEnabled,
            bool  raiseEvents = true,
            bool  useInternalBuffer = true,
            bool  enableNoiseGate = false,
            float noiseGateThreshold = 0.001f,
            float noiseFloorMinDB = -60f,
            float noiseFloorSmoothingFactor = 0.3f,
            bool  disableAutoVADRecording = true
        )
        {
            _startThresholdDB             = startThresholdDB;
            _endThresholdDB               = endThresholdDB;
            _attackTime                   = attackTime;
            _releaseTime                  = releaseTime;
            _minSilenceDuration           = minSilenceDuration;
            _minAmplitudeThreshold        = minAmplitudeThreshold;
            _significantAmplitudeThreshold= significantAmplitudeThreshold;
            _minPercentageNonZero         = minPercentageNonZero;
            _noiseFloorUpdateTime         = noiseFloorUpdateTime;
            _noiseMarginDB                = noiseMarginDB;
            _analysisWindowSize           = analysisWindowSize;
            _sampleRate                   = sampleRate;
            _maxRecordingSeconds          = maxRecordingSeconds;
            _speechToTextEnabled          = speechToTextEnabled;
            _raiseEvents                  = raiseEvents;
            _useInternalBuffer            = useInternalBuffer;
            _enableNoiseGate              = enableNoiseGate;
            _noiseGateThreshold           = noiseGateThreshold;
            _noiseFloorMinDB              = noiseFloorMinDB;
            _noiseFloorSmoothingFactor    = noiseFloorSmoothingFactor;
            _disableAutoVADRecording      = disableAutoVADRecording;
        }

        public void SetCancellationToken(CancellationTokenSource cts)
        {
            _cts = cts;
        }

        /// <summary>
        /// Allocates the internal audio buffer (at most 10 seconds of samples). Done on the
        /// calling thread: it is one small allocation, and Task.Run needs threads, which
        /// WebGL does not have (a CustomComponent provider can run there).
        /// https://docs.unity3d.com/Manual/webgl-technical-overview.html
        /// </summary>
        public Task InitializeAudioBufferAsync(int sampleRate, int maxRecordingSeconds)
        {
            int bufferSeconds = Mathf.Min(10, maxRecordingSeconds);
            _audioBuffer = new CircularBuffer(sampleRate * bufferSeconds);
            return Task.CompletedTask;
        }

        /// <summary>
        /// Begins the analysis coroutines on the passed-in MonoBehaviour (our main handler).
        /// </summary>
        /// <param name="audioProvider">The audio provider to use for input</param>
        /// <param name="runner">MonoBehaviour to run coroutines on</param>
        public void StartAnalysis(IAudioProvider audioProvider, MonoBehaviour runner)
        {
            StopAnalysis(runner);

            _analysisCoroutine = runner.StartCoroutine(AnalyzeAudioCoroutine(audioProvider));
            _noiseFloorCoroutine = runner.StartCoroutine(UpdateNoiseFloorCoroutine(audioProvider));
        }

        public void StopAnalysis(MonoBehaviour runner)
        {
            if (runner == null)
                return;

            if (_analysisCoroutine != null)
            {
                runner.StopCoroutine(_analysisCoroutine);
                _analysisCoroutine = null;
            }

            if (_noiseFloorCoroutine != null)
            {
                runner.StopCoroutine(_noiseFloorCoroutine);
                _noiseFloorCoroutine = null;
            }
        }

        /// <summary>
        /// Reads every new sample from the provider's looping clip, once per frame, in
        /// whole analysis windows. Reading the full delta since the last read (rather
        /// than one window per wake-up) means no audio is skipped at any frame rate, and
        /// waiting a frame (not scaled seconds) keeps it running while Time.timeScale is 0.
        /// https://docs.unity3d.com/ScriptReference/Microphone.GetPosition.html
        /// https://docs.unity3d.com/ScriptReference/AudioClip.GetData.html (reads wrap around the clip)
        /// </summary>
        private IEnumerator AnalyzeAudioCoroutine(IAudioProvider audioProvider)
        {
            int analysisWindowSamples = Mathf.Max(1, Mathf.RoundToInt(_analysisWindowSize * _sampleRate));
            float[] analysisBuffer    = new float[analysisWindowSamples];
            int lastReadPosition      = -1;

            while (true)
            {
                AudioClip clip = audioProvider.AudioClip;
                if (!_isProcessing && audioProvider.IsActive && clip != null)
                {
                    // The clip's real rate: a microphone may not support the requested one,
                    // and every event and recording must carry the rate of its samples.
                    // https://docs.unity3d.com/ScriptReference/AudioClip-frequency.html
                    if (clip.frequency > 0 && clip.frequency != _sampleRate)
                    {
                        _sampleRate = clip.frequency;
                        analysisWindowSamples = Mathf.Max(1, Mathf.RoundToInt(_analysisWindowSize * _sampleRate));
                        analysisBuffer = new float[analysisWindowSamples];
                    }

                    int clipSamples = clip.samples;
                    int currentPosition = audioProvider.GetCurrentPosition();
                    if (currentPosition >= 0 && clipSamples > analysisWindowSamples)
                    {
                        if (lastReadPosition < 0 || lastReadPosition >= clipSamples)
                            lastReadPosition = currentPosition; // start from "now"

                        // After a long stall, drop the oldest audio instead of processing a
                        // whole clip of stale (possibly overwritten) windows in one frame
                        lastReadPosition = MicrophoneReadCursor.SkipStale(lastReadPosition, currentPosition, clipSamples,
                            MicrophoneReadCursor.MaxCatchUpSamples(clipSamples, _sampleRate));

                        int windows = MicrophoneReadCursor.CompleteWindows(
                            lastReadPosition, currentPosition, clipSamples, analysisWindowSamples);

                        for (int i = 0; i < windows; i++)
                        {
                            if (audioProvider.GetAudioData(analysisBuffer, lastReadPosition))
                            {
                                ProcessAudioWindow(analysisBuffer);
                            }
                            lastReadPosition = MicrophoneReadCursor.Advance(lastReadPosition, analysisWindowSamples, clipSamples);
                        }
                    }
                }
                else
                {
                    lastReadPosition = -1;
                }

                yield return null;
            }
        }

        private IEnumerator UpdateNoiseFloorCoroutine(IAudioProvider audioProvider)
        {
            float[] sampleBuffer = new float[1024];

            while (true)
            {
                if (!_isActive && !_isProcessing && audioProvider.IsActive)
                {
                    int currentPosition = audioProvider.GetCurrentPosition();
                    if (currentPosition >= 0 && audioProvider.AudioClip != null)
                    {
                        int readPosition = (currentPosition - sampleBuffer.Length + audioProvider.AudioClip.samples) % audioProvider.AudioClip.samples;
                        if (audioProvider.GetAudioData(sampleBuffer, readPosition))
                        {
                            float currentRMSDB = CalculateRMSDecibels(sampleBuffer);

                            // Only update noise floor if audio is above minimum threshold (ignore extreme silence)
                            if (currentRMSDB > _noiseFloorMinDB)
                            {
                                _noiseFloorDB = Mathf.Lerp(_noiseFloorDB, currentRMSDB, _noiseFloorSmoothingFactor);
                            }
                        }
                    }
                }
                // Real time, so the noise floor keeps adapting while Time.timeScale is 0
                yield return new WaitForSecondsRealtime(_noiseFloorUpdateTime);
            }
        }

        private void ProcessAudioWindow(float[] window)
        {
            // Apply noise gate to suppress samples below threshold before analysis
            if (_enableNoiseGate)
            {
                ApplyNoiseGate(window);
            }

            // Calculate RMS (Root Mean Square) level and convert to decibels
            float rmsDB = CalculateRMSDecibels(window);
            _currentDB = rmsDB;
            _peakDB = Mathf.Max(_peakDB, rmsDB);

            // Check if any samples exceed minimum amplitude threshold for basic voice detection
            float maxAmplitude = window.Max(Mathf.Abs);
            _isVoiceDetected = maxAmplitude >= _minAmplitudeThreshold;

            // Apply envelope follower with attack/release dynamics for smooth level tracking
            // Attack time controls how quickly the envelope rises (voice onset)
            // Release time controls how quickly it falls (voice offset)
            float targetEnvelope = rmsDB;
            float rate = targetEnvelope > _currentEnvelope
                ? 1f - Mathf.Exp(-_analysisWindowSize / _attackTime)
                : 1f - Mathf.Exp(-_analysisWindowSize / _releaseTime);

            _currentEnvelope = Mathf.Lerp(_currentEnvelope, targetEnvelope, rate);

            // Calculate dynamic thresholds by adding noise floor + margin to base thresholds
            // This creates automatic gain control that adapts to ambient noise levels
            float activeThreshold = _noiseFloorDB + _noiseMarginDB + _startThresholdDB;
            float endThreshold = _noiseFloorDB + _noiseMarginDB + _endThresholdDB;

            // Always raise continuous data event for external listeners (e.g., SpeechCaptureController for push-to-talk)
            // External listeners decide whether to buffer based on their own state
            if (_raiseEvents)
            {
                OnVoiceCaptureData?.Invoke(this, new AudioCaptureEventArgs(
                    window, _sampleRate, _currentDB, _noiseFloorDB, _isVoiceDetected));
            }

            // State machine: Start recording when voice is detected AND envelope exceeds active threshold
            // Skip automatic recording if push-to-talk mode is enabled (disableAutoVADRecording = true)
            if (!_disableAutoVADRecording && _isVoiceDetected && _currentEnvelope > activeThreshold)
            {
                if (!_isActive)
                {
                    LoreMindLogger.LogAudioAnalysis("Starting recording due to voice detection.");
                    StartRecording();

                    if (_raiseEvents)
                    {
                        OnVoiceCaptureStarted?.Invoke(this, new AudioCaptureEventArgs(
                            window, _sampleRate, _currentDB, _noiseFloorDB, _isVoiceDetected));
                    }
                }
                _lastActiveTime = Time.unscaledTime;
            }
            else
            {
                float silenceDuration = Time.unscaledTime - _lastActiveTime;
                if (_isActive && silenceDuration > _minSilenceDuration)
                {
                    StopRecording();
                }
            }

            // Only store in buffer if we're using internal buffer
            if (_isActive && _useInternalBuffer)
            {
                lock (_audioLock)
                {
                    foreach (float sample in window)
                    {
                        _audioBuffer.Write(sample);
                    }
                }
            }
        }

        private float CalculateRMSDecibels(float[] samples)
        {
            float sumSquared = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                sumSquared += samples[i] * samples[i];
            }
            float rms = Mathf.Sqrt(sumSquared / samples.Length);
            return 20f * Mathf.Log10(Mathf.Max(rms, float.Epsilon));
        }

        /// <summary>
        /// Applies a noise gate to audio samples by zeroing out samples below the threshold.
        /// This reduces background noise and low-level hiss before voice detection analysis.
        /// The gate threshold is typically set very low (e.g., 0.001) to only affect digital noise.
        /// </summary>
        private void ApplyNoiseGate(float[] samples)
        {
            for (int i = 0; i < samples.Length; i++)
            {
                float amplitude = Mathf.Abs(samples[i]);
                // Zero out samples below gate threshold to reduce background noise
                if (amplitude < _noiseGateThreshold)
                {
                    samples[i] = 0f;
                }
            }
        }

        private void StartRecording()
        {
            if (!_isActive)
            {
                _isActive = true;
                _lastActiveTime = Time.unscaledTime;
                lock (_audioLock)
                {
                    _audioBuffer.Clear();
                }
            }
        }

        private void StopRecording()
        {
            if (_isActive)
            {
                _isActive = false;

                float[] recordedAudio = null;

                if (_useInternalBuffer)
                {
                    lock (_audioLock)
                    {
                        recordedAudio = _audioBuffer.GetLatest(_audioBuffer.Count);
                        _audioBuffer.Clear();
                    }
                }

                // Raise stop event before processing
                if (_raiseEvents)
                {
                    OnVoiceCaptureStopped?.Invoke(this, new AudioCaptureEventArgs(
                        recordedAudio, _sampleRate, _currentDB, _noiseFloorDB, _isVoiceDetected));
                }

                // Only process for speech-to-text if we're using internal buffer and it's enabled
                if (recordedAudio != null && recordedAudio.Length > 0 && _speechToTextEnabled)
                {
                    _ = TranscribeMicrophoneInputAsync(recordedAudio);
                }
            }
        }

        /// <summary>
        /// Transcribes a finished utterance with the configured provider (any
        /// ISpeechToTextProvider, Whisper or your own).
        /// </summary>
        private async Task TranscribeMicrophoneInputAsync(float[] audioData)
        {
            if (_sttService == null)
            {
                LoreMindLogger.LogWarning(LogCategory.SpeechToText, "Speech-to-text requested but no speech-to-text provider is configured.");
                return;
            }

            if (_isProcessing)
            {
                LoreMindLogger.LogWarning(LogCategory.SpeechToText, "Already processing audio. Please wait.");
                return;
            }

            _isProcessing = true;
            try
            {
                // Validate audio quality. Both sides are fractions (0..1): the
                // threshold is configured as a fraction of samples above the noise floor.
                int nonZeroSamples = audioData.Count(sample => Mathf.Abs(sample) > _minAmplitudeThreshold);
                float fractionNonZero = (float)nonZeroSamples / audioData.Length;

                if (fractionNonZero < _minPercentageNonZero)
                {
                    LoreMindLogger.LogWarning(LogCategory.SpeechToText, $"Audio validation failed - insufficient audio content ({fractionNonZero * 100f:F1}% non-zero)");
                    return;
                }

                // Send to STT provider (assume mono audio)
                string transcriptionResult = await _sttService.TranscribeAsync(audioData, _sampleRate, 1);

                LoreMindLogger.LogDebug(LogCategory.SpeechToText, $"Raw transcription: {LoreMindLogger.Content(transcriptionResult)}");

                if (string.IsNullOrEmpty(transcriptionResult))
                {
                    LoreMindLogger.LogWarning(LogCategory.SpeechToText, "No speech detected or transcription failed.");
                    return;
                }

                // Clean up transcription text
                string cleanedText = transcriptionResult.Trim();
                if (string.IsNullOrWhiteSpace(cleanedText))
                {
                    LoreMindLogger.LogWarning(LogCategory.SpeechToText, "No valid speech content after cleaning.");
                    return;
                }

                // Raise transcription completed event
                OnTranscriptionCompleted?.Invoke(this, cleanedText);
            }
            catch (OperationCanceledException)
            {
                LoreMindLogger.LogDebug(LogCategory.SpeechToText, "Audio processing was cancelled.");
            }
            catch (System.Exception e)
            {
                LoreMindLogger.LogError(LogCategory.SpeechToText, $"Error processing microphone input: {e.Message}");
            }
            finally
            {
                _isProcessing = false;
            }
        }
    }
}
