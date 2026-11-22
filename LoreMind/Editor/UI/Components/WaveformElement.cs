using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Peek.LoreMind.Editor.UI
{
    /// <summary>
    /// Custom waveform rendering via generateVisualContent.
    /// Uses Painter2D for GPU-accelerated line rendering.
    /// </summary>
    public class WaveformElement : VisualElement
    {
        private static Color WaveformColor => EditorGUIUtility.isProSkin
            ? new Color(0.4f, 0.7f, 1f) : new Color(0.2f, 0.5f, 0.85f);
        private static Color BackgroundColor => EditorGUIUtility.isProSkin
            ? new Color(0.1f, 0.1f, 0.15f) : new Color(0.88f, 0.88f, 0.9f);
        private static Color CenterLineColor => EditorGUIUtility.isProSkin
            ? new Color(0.3f, 0.3f, 0.35f) : new Color(0.7f, 0.7f, 0.72f);

        private float[] _downsampledPositive;
        private float[] _downsampledNegative;
        private int _displayResolution = 200;

        public WaveformElement()
        {
            AddToClassList("lm-waveform");
            style.height = 100;
            generateVisualContent += OnGenerateVisualContent;
        }

        /// <summary>
        /// Set the audio data to display.
        /// </summary>
        public void SetAudioData(float[] samples)
        {
            if (samples == null || samples.Length == 0)
            {
                _downsampledPositive = null;
                _downsampledNegative = null;
                MarkDirtyRepaint();
                return;
            }

            DownsampleAudio(samples);
            MarkDirtyRepaint();
        }

        /// <summary>
        /// Clear the waveform display.
        /// </summary>
        public new void Clear()
        {
            _downsampledPositive = null;
            _downsampledNegative = null;
            MarkDirtyRepaint();
        }

        private void DownsampleAudio(float[] samples)
        {
            int binSize = Mathf.Max(1, samples.Length / _displayResolution);
            int numBins = Mathf.Min(_displayResolution, samples.Length);

            _downsampledPositive = new float[numBins];
            _downsampledNegative = new float[numBins];

            for (int i = 0; i < numBins; i++)
            {
                float maxVal = 0f;
                float minVal = 0f;
                int start = i * binSize;
                int end = Mathf.Min(start + binSize, samples.Length);

                for (int j = start; j < end; j++)
                {
                    if (samples[j] > maxVal) maxVal = samples[j];
                    if (samples[j] < minVal) minVal = samples[j];
                }

                _downsampledPositive[i] = maxVal;
                _downsampledNegative[i] = minVal;
            }
        }

        private void OnGenerateVisualContent(MeshGenerationContext mgc)
        {
            var rect = contentRect;
            if (rect.width <= 0 || rect.height <= 0)
                return;

            var painter = mgc.painter2D;

            // Background
            painter.fillColor = BackgroundColor;
            painter.BeginPath();
            painter.MoveTo(new Vector2(0, 0));
            painter.LineTo(new Vector2(rect.width, 0));
            painter.LineTo(new Vector2(rect.width, rect.height));
            painter.LineTo(new Vector2(0, rect.height));
            painter.ClosePath();
            painter.Fill();

            float centerY = rect.height / 2f;

            // Center line
            painter.strokeColor = CenterLineColor;
            painter.lineWidth = 1f;
            painter.BeginPath();
            painter.MoveTo(new Vector2(0, centerY));
            painter.LineTo(new Vector2(rect.width, centerY));
            painter.Stroke();

            if (_downsampledPositive == null || _downsampledPositive.Length == 0)
                return;

            float amplitude = centerY * 0.9f;
            int numPoints = _downsampledPositive.Length;

            // Positive envelope
            painter.strokeColor = WaveformColor;
            painter.lineWidth = 1f;
            painter.BeginPath();
            for (int i = 0; i < numPoints; i++)
            {
                float x = (i / (float)numPoints) * rect.width;
                float y = centerY - _downsampledPositive[i] * amplitude;
                if (i == 0) painter.MoveTo(new Vector2(x, y));
                else painter.LineTo(new Vector2(x, y));
            }
            painter.Stroke();

            // Negative envelope
            painter.BeginPath();
            for (int i = 0; i < numPoints; i++)
            {
                float x = (i / (float)numPoints) * rect.width;
                float y = centerY - _downsampledNegative[i] * amplitude;
                if (i == 0) painter.MoveTo(new Vector2(x, y));
                else painter.LineTo(new Vector2(x, y));
            }
            painter.Stroke();
        }
    }
}
