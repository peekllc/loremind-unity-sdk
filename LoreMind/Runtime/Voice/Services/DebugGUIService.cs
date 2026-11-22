#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace Peek.LoreMind.Services
{
    /// <summary>
    /// Handles drawing the debug GUI for microphone levels and advanced settings (editor-only).
    /// </summary>
    public class DebugGUIService
    {
        private Texture2D _levelMeterTexture;
        private bool _showAdvancedSettings;
        private Vector2 _scrollPosition;

        /// <summary>
        /// Initializes debug textures used for rendering the level meter visualization.
        /// Must be called before drawing the debug GUI.
        /// </summary>
        public void InitializeDebugTextures()
        {
            _levelMeterTexture = new Texture2D(1, 1);
            _levelMeterTexture.SetPixel(0, 0, Color.white);
            _levelMeterTexture.Apply();
        }

        /// <summary>
        /// Draws the on-screen debug GUI overlay showing microphone levels and settings controls.
        /// Editor-only feature for real-time monitoring and adjustment of voice detection parameters.
        /// </summary>
        /// <param name="analysisService">Reference to the audio analysis service for reading current levels</param>
        /// <param name="showDebugGUI">Toggle for showing/hiding the debug GUI</param>
        /// <param name="monitorVolume">Current monitor volume level (0.0-1.0)</param>
        /// <param name="startThresholdDB">Voice detection start threshold in decibels (-60 to 0)</param>
        /// <param name="endThresholdDB">Voice detection end threshold in decibels (-60 to 0)</param>
        /// <param name="attackTime">Envelope follower attack time in seconds</param>
        /// <param name="releaseTime">Envelope follower release time in seconds</param>
        /// <param name="noiseMarginDB">Noise margin in decibels above noise floor</param>
        /// <param name="enableMonitoring">Toggle for audio monitoring/playback</param>
        /// <param name="inputHandler">Reference to the microphone input handler instance</param>
        public void DrawDebugGUI(
            ref AudioAnalysisService analysisService,
            ref bool showDebugGUI,
            ref float monitorVolume,
            ref float startThresholdDB,
            ref float endThresholdDB,
            ref float attackTime,
            ref float releaseTime,
            ref float noiseMarginDB,
            ref bool enableMonitoring,
            MicrophoneInputHandler inputHandler
        )
        {
            float padding = 10f;
            float width   = 300f;
            float height  = _showAdvancedSettings ? 500f : 200f;

            GUILayout.BeginArea(new Rect(Screen.width - width - padding, padding, width, height));

            GUI.backgroundColor = new Color(0, 0, 0, 0.8f);
            GUILayout.BeginVertical("box");

            GUILayout.Label("Microphone Monitor", EditorStyles.boldLabel);

            GUILayout.Label($"Current Level: {analysisService.CurrentDB:F1} dB");
            GUILayout.Label($"Noise Floor: {analysisService.NoiseFloorDB:F1} dB");

            DrawLevelMeter(analysisService.CurrentDB, startThresholdDB, endThresholdDB);

            if (GUILayout.Button("Reset Peak"))
            {
                // If needed, we could store a peak reference in analysisService
                // (Currently doesn't have a direct "peak" reset, but you could add it.)
            }

            _showAdvancedSettings = GUILayout.Toggle(_showAdvancedSettings, "Show Advanced Settings");

            if (_showAdvancedSettings)
            {
                _scrollPosition = GUILayout.BeginScrollView(_scrollPosition, false, true);

                GUILayout.Label("Settings", EditorStyles.boldLabel);

                monitorVolume = DrawSlider("Monitor Volume", monitorVolume, 0f, 1f);
                startThresholdDB = DrawSlider("Start Threshold", startThresholdDB, -60f, 0f);
                endThresholdDB   = DrawSlider("End Threshold", endThresholdDB, -60f, 0f);
                attackTime       = DrawSlider("Attack Time", attackTime, 0.01f, 0.5f);
                releaseTime      = DrawSlider("Release Time", releaseTime, 0.1f, 1.0f);
                noiseMarginDB    = DrawSlider("Noise Margin", noiseMarginDB, 1f, 10f);

                GUILayout.EndScrollView();
            }

            GUILayout.EndVertical();
            GUILayout.EndArea();
        }

        private float DrawSlider(string label, float value, float min, float max)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(100));
            float newValue = GUILayout.HorizontalSlider(value, min, max);
            GUILayout.Label($"{newValue:F2}", GUILayout.Width(50));
            GUILayout.EndHorizontal();
            return newValue;
        }

        private void DrawLevelMeter(float currentDB, float startThresholdDB, float endThresholdDB)
        {
            const int meterHeight = 20;
            Rect meterRect = GUILayoutUtility.GetRect(GUIContent.none, GUIStyle.none, GUILayout.Height(meterHeight));
            GUI.Box(meterRect, "");

            float normalizedLevel = Mathf.InverseLerp(-60f, 0f, currentDB);
            Rect levelRect = new Rect(meterRect.x, meterRect.y, meterRect.width * normalizedLevel, meterRect.height);

            Color levelColor = Color.green;
            if (currentDB > -20f) levelColor = Color.yellow;
            if (currentDB > -10f) levelColor = Color.red;

            GUI.color = levelColor;
            GUI.DrawTexture(levelRect, _levelMeterTexture);
            GUI.color = Color.white;

            float startX = Mathf.InverseLerp(-60f, 0f, startThresholdDB) * meterRect.width;
            float endX   = Mathf.InverseLerp(-60f, 0f, endThresholdDB)   * meterRect.width;

            GUI.color = Color.yellow;
            GUI.DrawTexture(new Rect(meterRect.x + startX, meterRect.y, 2, meterRect.height), _levelMeterTexture);
            GUI.color = Color.red;
            GUI.DrawTexture(new Rect(meterRect.x + endX, meterRect.y, 2, meterRect.height), _levelMeterTexture);
            GUI.color = Color.white;
        }

        public void CleanupDebugTexture()
        {
            if (_levelMeterTexture != null)
            {
                Object.Destroy(_levelMeterTexture);
            }
        }
    }
}
#endif