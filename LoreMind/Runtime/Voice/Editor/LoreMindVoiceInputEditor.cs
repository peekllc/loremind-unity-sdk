#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using Peek.LoreMind.Core;
#if LOREMIND_WHISPER
using Whisper;
#endif

namespace Peek.LoreMind.Voice.Editor
{
    /// <summary>
    /// Custom inspector for LoreMindVoiceInput.
    /// </summary>
    [CustomEditor(typeof(LoreMindVoiceInput))]
    public class LoreMindVoiceInputEditor : UnityEditor.Editor
    {
        private LoreMindVoiceInput _voiceInput;

        private GUIStyle _headerStyle;
        private GUIStyle _statusBoxStyle;
        private Color _activeColor = new Color(0.3f, 0.8f, 0.3f);
        private Color _warningColor = new Color(0.9f, 0.7f, 0.2f);
        private Color _errorColor = new Color(0.8f, 0.3f, 0.3f);
        private Color _inactiveColor = new Color(0.5f, 0.5f, 0.5f);

        private void OnEnable()
        {
            _voiceInput = (LoreMindVoiceInput)target;
        }

        public override void OnInspectorGUI()
        {
            InitializeStyles();
            serializedObject.Update();

            // Check STT configuration
            DrawSTTConfiguration();

            EditorGUILayout.Space(10);

            // Capture Mode
            DrawCaptureMode();

            EditorGUILayout.Space(10);

            // Auto-Response
            DrawAutoResponse();

            EditorGUILayout.Space(10);

            // Events
            DrawEvents();

            EditorGUILayout.Space(10);

            // Runtime Status
            DrawRuntimeStatus();

            serializedObject.ApplyModifiedProperties();

            if (Application.isPlaying)
            {
                Repaint();
            }
        }

        private void InitializeStyles()
        {
            if (_headerStyle == null)
            {
                _headerStyle = new GUIStyle(EditorStyles.boldLabel)
                {
                    fontSize = 12,
                    margin = new RectOffset(0, 0, 10, 5)
                };
            }

            if (_statusBoxStyle == null)
            {
                _statusBoxStyle = new GUIStyle(EditorStyles.helpBox)
                {
                    padding = new RectOffset(10, 10, 10, 10),
                    margin = new RectOffset(0, 0, 5, 5)
                };
            }
        }

        private void DrawSTTConfiguration()
        {
            var settings = LoreMindProjectSettings.Instance;
            bool sttEnabled = settings != null && settings.enableSTT;

            if (!sttEnabled)
            {
                EditorGUILayout.HelpBox(
                    "Voice input requires Speech-to-Text to be enabled.\n\n" +
                    "Enable STT in:\n" +
                    "Window > LoreMind > Control Panel > Voice tab",
                    MessageType.Warning);

                if (GUILayout.Button("Open Control Panel"))
                {
                    EditorApplication.ExecuteMenuItem("Window/LoreMind/Control Panel");
                }

                EditorGUILayout.Space(5);
            }
            else
            {
                #if !LOREMIND_WHISPER
                EditorGUILayout.HelpBox(
                    "whisper.unity package not detected.\n\n" +
                    "Install via Package Manager > + > Add package from git URL:\n" +
                    LoreMindPackages.WhisperUnityGitUrl + "\n\n" +
                    "The LOREMIND_WHISPER define will be added automatically.",
                    MessageType.Error);

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Copy Git URL"))
                {
                    GUIUtility.systemCopyBuffer = LoreMindPackages.WhisperUnityGitUrl;
                }
                if (GUILayout.Button("View on GitHub"))
                {
                    Application.OpenURL(LoreMindPackages.WhisperUnityRepositoryUrl);
                }
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.Space(5);
                #else
                EditorGUILayout.BeginVertical(_statusBoxStyle);
                EditorGUILayout.LabelField("Speech-to-Text: Enabled (Whisper)", EditorStyles.boldLabel);
                EditorGUILayout.LabelField(string.IsNullOrEmpty(settings.whisperLanguage) ? "Language: the WhisperManager's own setting" : $"Language: {settings.whisperLanguage}", EditorStyles.miniLabel);
                EditorGUILayout.EndVertical();

                // Check for WhisperManager in scene
                var whisperManager = Object.FindFirstObjectByType<WhisperManager>();
                if (whisperManager == null)
                {
                    EditorGUILayout.HelpBox(
                        "WhisperManager not found in scene.\n" +
                        "Add one via Window > LoreMind > Control Panel > Voice tab, " +
                        "or click the button below.",
                        MessageType.Warning);

                    if (GUILayout.Button("Add WhisperManager to Scene"))
                    {
                        var go = new GameObject("Whisper Manager");
                        go.AddComponent<WhisperManager>();
                        Undo.RegisterCreatedObjectUndo(go, "Create Whisper Manager");
                        Selection.activeGameObject = go;
                        EditorGUIUtility.PingObject(go);
                    }

                    EditorGUILayout.Space(5);
                }
                #endif
            }
        }

        private void DrawCaptureMode()
        {
            EditorGUILayout.LabelField("Capture Mode", _headerStyle);

            EditorGUILayout.PropertyField(serializedObject.FindProperty("_pushToTalk"),
                new GUIContent("Push-to-Talk", "Hold a key to capture voice"));

            var pushToTalkProp = serializedObject.FindProperty("_pushToTalk");
            if (pushToTalkProp.boolValue)
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty("_pushToTalkKey"),
                    new GUIContent("Key", "Key to hold for capture"));
            }
            else
            {
                EditorGUILayout.HelpBox(
                    "Call StartCapture() and StopCapture() from your code to control voice input.",
                    MessageType.Info);
            }

            EditorGUILayout.PropertyField(serializedObject.FindProperty("_maxRecordingSeconds"),
                new GUIContent("Max Duration", "Maximum recording length in seconds"));

            EditorGUILayout.PropertyField(serializedObject.FindProperty("_minRecordingSeconds"),
                new GUIContent("Min Duration", "Minimum recording length to process"));
        }

        private void DrawAutoResponse()
        {
            EditorGUILayout.LabelField("Auto-Response (Optional)", _headerStyle);

            EditorGUILayout.HelpBox(
                "Optionally wire transcription directly to a LoreMindNPC.\n" +
                "You can also handle OnTranscription in code or via Events below.",
                MessageType.None);

            EditorGUILayout.PropertyField(serializedObject.FindProperty("_targetNPC"),
                new GUIContent("Target NPC", "NPC to automatically send transcription to"));

            EditorGUILayout.PropertyField(serializedObject.FindProperty("_minimumTextLength"),
                new GUIContent("Min Text Length", "Minimum characters to send to NPC"));
        }

        private void DrawEvents()
        {
            EditorGUILayout.LabelField("Events", _headerStyle);

            EditorGUILayout.PropertyField(serializedObject.FindProperty("_onCaptureStarted"),
                new GUIContent("On Capture Started"));

            EditorGUILayout.PropertyField(serializedObject.FindProperty("_onCaptureStopped"),
                new GUIContent("On Capture Stopped"));

            EditorGUILayout.PropertyField(serializedObject.FindProperty("_onTranscription"),
                new GUIContent("On Transcription", "Called with transcribed text"));

            EditorGUILayout.PropertyField(serializedObject.FindProperty("_onError"),
                new GUIContent("On Error"));
        }

        private void DrawRuntimeStatus()
        {
            if (!Application.isPlaying)
                return;

            EditorGUILayout.LabelField("Runtime Status", _headerStyle);
            EditorGUILayout.BeginVertical(_statusBoxStyle);

            // Capturing status
            DrawStatusRow("Capturing", _voiceInput.IsCapturing, _voiceInput.IsCapturing ? _activeColor : _inactiveColor);

            if (_voiceInput.IsCapturing)
            {
                EditorGUILayout.LabelField($"Duration: {_voiceInput.CaptureDuration:F1}s", EditorStyles.miniLabel);
            }

            // Transcribing status
            DrawStatusRow("Transcribing", _voiceInput.IsTranscribing, _voiceInput.IsTranscribing ? _warningColor : _inactiveColor);

            // Last transcription
            if (!string.IsNullOrEmpty(_voiceInput.LastTranscription))
            {
                EditorGUILayout.Space(5);
                EditorGUILayout.LabelField("Last Transcription:", EditorStyles.boldLabel);
                EditorGUILayout.SelectableLabel(_voiceInput.LastTranscription, EditorStyles.textArea, GUILayout.MinHeight(40));
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawStatusRow(string label, bool isActive, Color color)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(label, GUILayout.Width(100));

            Color prevColor = GUI.color;
            GUI.color = color;
            EditorGUILayout.LabelField(isActive ? "ACTIVE" : "Idle", EditorStyles.boldLabel);
            GUI.color = prevColor;

            EditorGUILayout.EndHorizontal();
        }
    }
}
#endif
