#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using Peek.LoreMind.Core;

namespace Peek.LoreMind
{
    /// <summary>
    /// Custom inspector for MicrophoneInputHandler with organized sections and helpful guidance.
    /// </summary>
    [CustomEditor(typeof(MicrophoneInputHandler))]
    public class MicrophoneInputHandlerEditor : UnityEditor.Editor
    {
        private GUIStyle _headerStyle;
        private bool _showAdvancedSettings = false;

        public override void OnInspectorGUI()
        {
            InitializeStyles();

            MicrophoneInputHandler handler = (MicrophoneInputHandler)target;
            serializedObject.Update();

            // Header info
            EditorGUILayout.HelpBox(
                "MicrophoneInputHandler manages low-level audio capture and analysis. " +
                "For most use cases, use LoreMindVoiceInput for a higher-level interface.",
                MessageType.Info);

            EditorGUILayout.Space(5);

            // Processing Options
            DrawProcessingSection();

            EditorGUILayout.Space(5);

            // Monitoring
            DrawMonitoringSection();

            EditorGUILayout.Space(5);

            // Advanced Settings (Read-Only)
            DrawAdvancedSettingsSection(handler);

            EditorGUILayout.Space(10);

            // Global Settings Help
            EditorGUILayout.HelpBox(
                "Configure global audio and detection settings in:\n" +
                "Window > LoreMind > Control Panel > Settings",
                MessageType.Info);

            serializedObject.ApplyModifiedProperties();
        }

        private void InitializeStyles()
        {
            if (_headerStyle == null)
            {
                _headerStyle = new GUIStyle(EditorStyles.boldLabel)
                {
                    fontSize = 12,
                    margin = new RectOffset(0, 0, 5, 5)
                };
            }
        }


        private void DrawProcessingSection()
        {
            EditorGUILayout.LabelField("Processing Options", _headerStyle);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            // Push-to-Talk Mode (most important setting)
            SerializedProperty pushToTalkMode = serializedObject.FindProperty("pushToTalkMode");
            EditorGUILayout.PropertyField(pushToTalkMode, new GUIContent("Push-to-Talk Mode",
                "If enabled, voice recording only starts when triggered by LoreMindVoiceInput (push-to-talk key). " +
                "If disabled, recording starts automatically when voice is detected."));

            if (!pushToTalkMode.boolValue)
            {
                EditorGUILayout.HelpBox(
                    "Automatic voice detection is enabled. Recording will start automatically when speech is detected.",
                    MessageType.Warning);
            }

            EditorGUILayout.Space(3);

            SerializedProperty useInternalBuffer = serializedObject.FindProperty("useInternalBuffer");
            EditorGUILayout.PropertyField(useInternalBuffer, new GUIContent("Use Internal Buffer",
                "Enable built-in audio buffer for speech processing. Disable if handling audio yourself."));

            SerializedProperty raiseAudioEvents = serializedObject.FindProperty("raiseAudioEvents");
            GUI.enabled = useInternalBuffer.boolValue || raiseAudioEvents.boolValue;
            EditorGUILayout.PropertyField(raiseAudioEvents, new GUIContent("Raise Audio Events",
                "Fire events with captured audio data. Required if internal buffer is disabled."));
            GUI.enabled = true;

            if (!useInternalBuffer.boolValue)
            {
                EditorGUILayout.HelpBox(
                    "Internal buffer disabled. Audio events will automatically be enabled for external processing.",
                    MessageType.Info);
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawMonitoringSection()
        {
            EditorGUILayout.LabelField("Monitoring Settings", _headerStyle);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            SerializedProperty monitorOutput = serializedObject.FindProperty("monitorOutput");
            EditorGUILayout.PropertyField(monitorOutput, new GUIContent("Monitor Output",
                "AudioSource for monitoring microphone input through speakers/headphones"));

            SerializedProperty enableMonitoring = serializedObject.FindProperty("enableMonitoring");
            GUI.enabled = monitorOutput.objectReferenceValue != null;

            if (!GUI.enabled && enableMonitoring.boolValue)
            {
                enableMonitoring.boolValue = false;
            }

            EditorGUILayout.PropertyField(enableMonitoring, new GUIContent("Enable Monitoring",
                "Play microphone input through speakers in real-time"));

            if (!GUI.enabled)
            {
                EditorGUILayout.HelpBox("Assign an AudioSource to enable monitoring.", MessageType.Info);
            }

            GUI.enabled = true;

            if (enableMonitoring.boolValue && monitorOutput.objectReferenceValue != null)
            {
                EditorGUI.indentLevel++;

                SerializedProperty monitorVolume = serializedObject.FindProperty("monitorVolume");
                EditorGUILayout.PropertyField(monitorVolume, new GUIContent("Monitor Volume",
                    "Volume level for monitored audio playback"));

                SerializedProperty showDebugGUI = serializedObject.FindProperty("showDebugGUI");
                EditorGUILayout.PropertyField(showDebugGUI, new GUIContent("Show Debug GUI",
                    "Display real-time audio levels and detection status overlay"));

                EditorGUI.indentLevel--;
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawAdvancedSettingsSection(MicrophoneInputHandler handler)
        {
            _showAdvancedSettings = EditorGUILayout.Foldout(_showAdvancedSettings, "Advanced Voice Detection Settings (Read-Only)", true);

            if (!_showAdvancedSettings)
                return;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUILayout.HelpBox(
                "These are advanced voice detection settings. " +
                "Configure global settings in the Control Panel (Window > LoreMind > Control Panel > Voice).",
                MessageType.Info);

            EditorGUILayout.Space(3);

            // Voice Detection Thresholds
            EditorGUILayout.LabelField("Voice Detection Thresholds", EditorStyles.boldLabel);
            EditorGUI.indentLevel++;

            SerializedProperty startThresholdDB = serializedObject.FindProperty("startThresholdDB");
            EditorGUILayout.LabelField("Start Threshold", $"{startThresholdDB.floatValue:F1} dB");

            SerializedProperty endThresholdDB = serializedObject.FindProperty("endThresholdDB");
            EditorGUILayout.LabelField("End Threshold", $"{endThresholdDB.floatValue:F1} dB");

            SerializedProperty noiseMarginDB = serializedObject.FindProperty("noiseMarginDB");
            EditorGUILayout.LabelField("Noise Margin", $"{noiseMarginDB.floatValue:F1} dB");

            EditorGUI.indentLevel--;
            EditorGUILayout.Space(3);

            // Envelope Follower
            EditorGUILayout.LabelField("Envelope Follower", EditorStyles.boldLabel);
            EditorGUI.indentLevel++;

            SerializedProperty attackTime = serializedObject.FindProperty("attackTime");
            EditorGUILayout.LabelField("Attack Time", $"{attackTime.floatValue:F3} s");

            SerializedProperty releaseTime = serializedObject.FindProperty("releaseTime");
            EditorGUILayout.LabelField("Release Time", $"{releaseTime.floatValue:F2} s");

            SerializedProperty minSilenceDuration = serializedObject.FindProperty("minSilenceDuration");
            EditorGUILayout.LabelField("Min Silence Duration", $"{minSilenceDuration.floatValue:F2} s");

            EditorGUI.indentLevel--;
            EditorGUILayout.Space(3);

            // Amplitude Settings
            EditorGUILayout.LabelField("Amplitude Thresholds", EditorStyles.boldLabel);
            EditorGUI.indentLevel++;

            SerializedProperty minAmplitudeThreshold = serializedObject.FindProperty("minAmplitudeThreshold");
            EditorGUILayout.LabelField("Minimum Amplitude", $"{minAmplitudeThreshold.floatValue:F4}");

            SerializedProperty significantAmplitudeThreshold = serializedObject.FindProperty("significantAmplitudeThreshold");
            EditorGUILayout.LabelField("Significant Amplitude", $"{significantAmplitudeThreshold.floatValue:F3}");

            SerializedProperty minPercentageNonZero = serializedObject.FindProperty("minPercentageNonZero");
            EditorGUILayout.LabelField("Min Non-Zero %", $"{(minPercentageNonZero.floatValue * 100):F1}%");

            EditorGUI.indentLevel--;
            EditorGUILayout.Space(3);

            // Noise Floor (Editable)
            EditorGUILayout.LabelField("Noise Floor Tracking (Configurable)", EditorStyles.boldLabel);
            EditorGUI.indentLevel++;

            SerializedProperty noiseFloorUpdateTime = serializedObject.FindProperty("noiseFloorUpdateTime");
            EditorGUILayout.LabelField("Update Interval", $"{noiseFloorUpdateTime.floatValue:F2} s");

            SerializedProperty noiseFloorMinDB = serializedObject.FindProperty("noiseFloorMinDB");
            EditorGUILayout.PropertyField(noiseFloorMinDB, new GUIContent("Noise Floor Min dB"));

            SerializedProperty noiseFloorSmoothingFactor = serializedObject.FindProperty("noiseFloorSmoothingFactor");
            EditorGUILayout.PropertyField(noiseFloorSmoothingFactor, new GUIContent("Smoothing Factor"));

            EditorGUI.indentLevel--;
            EditorGUILayout.Space(3);

            // Audio Configuration
            EditorGUILayout.LabelField("Audio Configuration", EditorStyles.boldLabel);
            EditorGUI.indentLevel++;

            SerializedProperty analysisWindowSize = serializedObject.FindProperty("analysisWindowSize");
            EditorGUILayout.LabelField("Analysis Window", $"{analysisWindowSize.floatValue:F3} s");

            SerializedProperty sampleRate = serializedObject.FindProperty("sampleRate");
            EditorGUILayout.LabelField("Sample Rate", $"{sampleRate.intValue} Hz");

            SerializedProperty maxRecordingSeconds = serializedObject.FindProperty("maxRecordingSeconds");
            EditorGUILayout.LabelField("Max Recording", $"{maxRecordingSeconds.intValue} s");

            EditorGUI.indentLevel--;
            EditorGUILayout.Space(3);

            // Noise Gate
            EditorGUILayout.LabelField("Noise Gate", EditorStyles.boldLabel);
            EditorGUI.indentLevel++;

            SerializedProperty enableNoiseGate = serializedObject.FindProperty("enableNoiseGate");
            EditorGUILayout.LabelField("Enabled", enableNoiseGate.boolValue ? "Yes" : "No");

            if (enableNoiseGate.boolValue)
            {
                SerializedProperty noiseGateThreshold = serializedObject.FindProperty("noiseGateThreshold");
                EditorGUILayout.LabelField("Threshold", $"{noiseGateThreshold.floatValue:F4}");
            }

            EditorGUI.indentLevel--;

            EditorGUILayout.EndVertical();
        }
    }
}
#endif
