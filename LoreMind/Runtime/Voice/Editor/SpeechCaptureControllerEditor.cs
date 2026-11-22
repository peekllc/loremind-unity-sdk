#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace Peek.LoreMind
{
    /// <summary>
    /// Custom inspector for SpeechCaptureController with real-time capture status.
    /// </summary>
    [CustomEditor(typeof(SpeechCaptureController))]
    public class SpeechCaptureControllerEditor : UnityEditor.Editor
    {
        private SpeechCaptureController _controller;

        // Visual feedback
        private GUIStyle _headerStyle;
        private GUIStyle _statusStyle;
        private Color _activeColor = new Color(0.3f, 0.8f, 0.3f);
        private Color _inactiveColor = new Color(0.5f, 0.5f, 0.5f);

        private void OnEnable()
        {
            _controller = (SpeechCaptureController)target;
        }

        public override void OnInspectorGUI()
        {
            InitializeStyles();
            serializedObject.Update();

            // Usage info
            EditorGUILayout.HelpBox(
                "Manual capture control: Call StartCapture() to begin recording, " +
                "StopCapture() to end and receive audio via OnCaptureComplete.\n\n" +
                "Configure STT provider in Window > LoreMind > Control Panel > Speech-To-Text tab",
                MessageType.Info);

            EditorGUILayout.Space(10);

            // Real-time status
            DrawStatusSection();

            EditorGUILayout.Space(10);

            // Events
            DrawEvents();

            serializedObject.ApplyModifiedProperties();

            // Repaint in play mode for real-time updates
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

            if (_statusStyle == null)
            {
                _statusStyle = new GUIStyle(EditorStyles.helpBox)
                {
                    padding = new RectOffset(10, 10, 10, 10),
                    margin = new RectOffset(0, 0, 5, 5)
                };
            }
        }

        private void DrawStatusSection()
        {
            EditorGUILayout.LabelField("Real-Time Status", _headerStyle);

            EditorGUILayout.BeginVertical(_statusStyle);

            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox("Enter Play Mode to see real-time status", MessageType.Info);
            }
            else
            {
                // Capturing status
                DrawStatusRow("Capturing", _controller.IsCapturing);

                if (_controller.IsCapturing)
                {
                    EditorGUILayout.LabelField($"  Duration: {_controller.CaptureDuration:F2}s", EditorStyles.miniLabel);
                }
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawStatusRow(string label, bool isActive)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(label, GUILayout.Width(100));

            Color previousColor = GUI.color;
            GUI.color = isActive ? _activeColor : _inactiveColor;

            EditorGUILayout.LabelField(isActive ? "● ACTIVE" : "○ Inactive", EditorStyles.boldLabel);

            GUI.color = previousColor;
            EditorGUILayout.EndHorizontal();
        }

        private void DrawEvents()
        {
            EditorGUILayout.LabelField("Events", _headerStyle);

            SerializedProperty onCaptureComplete = serializedObject.FindProperty("_onCaptureComplete");
            SerializedProperty onTranscriptionComplete = serializedObject.FindProperty("_onTranscriptionComplete");

            EditorGUILayout.PropertyField(onCaptureComplete);
            EditorGUILayout.PropertyField(onTranscriptionComplete);
        }
    }
}
#endif
