using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Peek.LoreMind.Editor.UI
{
    /// <summary>
    /// Custom score chart rendering via generateVisualContent.
    /// Uses Painter2D for GPU-accelerated line rendering.
    /// </summary>
    public class ScoreChartElement : VisualElement
    {
        private static Color BackgroundColor => EditorGUIUtility.isProSkin
            ? new Color(0.1f, 0.1f, 0.15f) : new Color(0.88f, 0.88f, 0.9f);
        private static Color GridColor => EditorGUIUtility.isProSkin
            ? new Color(0.3f, 0.3f, 0.3f) : new Color(0.72f, 0.72f, 0.72f);
        private static Color LineColor => EditorGUIUtility.isProSkin
            ? new Color(0.3f, 0.8f, 0.3f) : new Color(0.2f, 0.6f, 0.2f);
        private static Color LabelColor => EditorGUIUtility.isProSkin
            ? new Color(0.7f, 0.7f, 0.7f) : new Color(0.3f, 0.3f, 0.3f);

        private readonly List<float> _scores = new List<float>();
        private float _minScore = float.MaxValue;
        private float _maxScore = float.MinValue;
        private const int MaxDisplayPoints = 500;

        public float CurrentScore => _scores.Count > 0 ? _scores[_scores.Count - 1] : 0f;
        public float BestScore => _maxScore == float.MinValue ? 0f : _maxScore;
        public int DataPointCount => _scores.Count;

        public ScoreChartElement()
        {
            AddToClassList("lm-score-chart");
            style.height = 150;
            generateVisualContent += OnGenerateVisualContent;
        }

        /// <summary>
        /// Add a new score data point.
        /// </summary>
        public void AddScore(float score)
        {
            _scores.Add(score);
            if (score < _minScore) _minScore = score;
            if (score > _maxScore) _maxScore = score;
            MarkDirtyRepaint();
        }

        /// <summary>
        /// Set all scores at once (e.g., from a saved session).
        /// </summary>
        public void SetScores(List<float> scores)
        {
            _scores.Clear();
            _minScore = float.MaxValue;
            _maxScore = float.MinValue;

            if (scores != null)
            {
                _scores.AddRange(scores);
                foreach (var s in scores)
                {
                    if (s < _minScore) _minScore = s;
                    if (s > _maxScore) _maxScore = s;
                }
            }
            MarkDirtyRepaint();
        }

        /// <summary>
        /// Clear all data.
        /// </summary>
        public new void Clear()
        {
            _scores.Clear();
            _minScore = float.MaxValue;
            _maxScore = float.MinValue;
            MarkDirtyRepaint();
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

            // Grid lines
            DrawGrid(painter, rect);

            if (_scores.Count < 2)
                return;

            // Downsample if needed
            float[] displayData = GetDisplayData();
            if (displayData.Length < 2)
                return;

            float range = _maxScore - _minScore;
            if (range <= 0) range = 1f;

            float margin = 10f;
            float plotWidth = rect.width - margin * 2;
            float plotHeight = rect.height - margin * 2;

            // Data line
            painter.strokeColor = LineColor;
            painter.lineWidth = 2f;
            painter.BeginPath();

            for (int i = 0; i < displayData.Length; i++)
            {
                float x = margin + (i / (float)(displayData.Length - 1)) * plotWidth;
                float normalized = (displayData[i] - _minScore) / range;
                float y = rect.height - margin - normalized * plotHeight;

                if (i == 0) painter.MoveTo(new Vector2(x, y));
                else painter.LineTo(new Vector2(x, y));
            }
            painter.Stroke();
        }

        private void DrawGrid(Painter2D painter, Rect rect)
        {
            painter.strokeColor = GridColor;
            painter.lineWidth = 0.5f;

            // 5 horizontal lines
            for (int i = 0; i <= 4; i++)
            {
                float y = (i / 4f) * rect.height;
                painter.BeginPath();
                painter.MoveTo(new Vector2(0, y));
                painter.LineTo(new Vector2(rect.width, y));
                painter.Stroke();
            }

            // 10 vertical lines
            for (int i = 0; i <= 9; i++)
            {
                float x = (i / 9f) * rect.width;
                painter.BeginPath();
                painter.MoveTo(new Vector2(x, 0));
                painter.LineTo(new Vector2(x, rect.height));
                painter.Stroke();
            }
        }

        private float[] GetDisplayData()
        {
            if (_scores.Count <= MaxDisplayPoints)
                return _scores.ToArray();

            // Downsample
            float[] result = new float[MaxDisplayPoints];
            float step = (float)_scores.Count / MaxDisplayPoints;

            for (int i = 0; i < MaxDisplayPoints; i++)
            {
                int idx = Mathf.Min((int)(i * step), _scores.Count - 1);
                result[i] = _scores[idx];
            }
            return result;
        }
    }
}
