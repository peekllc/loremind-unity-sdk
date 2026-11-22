#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.UIElements;

namespace Peek.LoreMind.Editor.Scanner
{
    /// <summary>
    /// Custom VisualElement that renders a credit estimate bar.
    /// Bar shows total balance, with the estimated scan cost highlighted from the left.
    /// </summary>
    public class CreditBarElement : VisualElement
    {
        private float _cost;
        private float _available;
        private int _fileCount;

        private readonly Label _topLeft;
        private readonly Label _topRight;
        private readonly VisualElement _bar;
        private readonly Label _bottomLeft;
        private readonly Label _bottomRight;

        private const float BAR_HEIGHT = 16f;
        private const float BAR_RADIUS = 3f;

        public CreditBarElement()
        {
            AddToClassList("lm-scanner-credit-bar");

            // Top labels row
            var topRow = new VisualElement();
            topRow.AddToClassList("lm-scanner-credit-bar__label");
            _topLeft = new Label();
            _topRight = new Label();
            topRow.Add(_topLeft);
            topRow.Add(_topRight);
            Add(topRow);

            // Bar
            _bar = new VisualElement();
            _bar.style.height = BAR_HEIGHT;
            _bar.style.marginTop = 4;
            _bar.style.marginBottom = 4;
            _bar.style.borderTopLeftRadius = BAR_RADIUS;
            _bar.style.borderTopRightRadius = BAR_RADIUS;
            _bar.style.borderBottomLeftRadius = BAR_RADIUS;
            _bar.style.borderBottomRightRadius = BAR_RADIUS;
            _bar.style.overflow = Overflow.Hidden;
            _bar.generateVisualContent += OnGenerateVisualContent;
            Add(_bar);

            // Bottom labels row
            var bottomRow = new VisualElement();
            bottomRow.AddToClassList("lm-scanner-credit-bar__label");
            _bottomLeft = new Label();
            _bottomRight = new Label();
            bottomRow.Add(_bottomLeft);
            bottomRow.Add(_bottomRight);
            Add(bottomRow);
        }

        /// <summary>
        /// Updates the credit bar with new values.
        /// </summary>
        public void SetValues(float cost, float available, int fileCount)
        {
            _cost = cost;
            _available = available;
            _fileCount = fileCount;

            bool canAfford = available >= cost;
            float remaining = available - cost;
            float pct = available > 0 ? Mathf.Clamp01(cost / available) * 100f : 0f;

            _topLeft.text = $"Est. cost: ~{FormatCredits(cost)} ({pct:F1}% of balance)";
            _topRight.text = $"Balance: {FormatCredits(available)}";

            if (canAfford)
            {
                _bottomLeft.text = $"~{FormatCredits(remaining)} remaining after scan";
                _bottomLeft.RemoveFromClassList("lm-color--error");
            }
            else
            {
                _bottomLeft.text = $"Need ~{FormatCredits(cost - available)} more credits";
                _bottomLeft.AddToClassList("lm-color--error");
            }

            _bottomRight.text = $"{fileCount} file{(fileCount != 1 ? "s" : "")}";

            _bar.MarkDirtyRepaint();
        }

        private void OnGenerateVisualContent(MeshGenerationContext mgc)
        {
            var painter = mgc.painter2D;
            float width = _bar.contentRect.width;
            float height = _bar.contentRect.height;

            if (width <= 0 || height <= 0) return;

            bool canAfford = _available >= _cost;

            // Full bar background = total balance (dark, muted)
            painter.fillColor = new Color(0.2f, 0.28f, 0.22f);
            DrawRect(painter, 0, 0, width, height);

            if (_available > 0)
            {
                float costRatio = Mathf.Clamp01(_cost / _available);

                // Cost portion: fills from the LEFT
                Color costColor = canAfford
                    ? new Color(0.35f, 0.6f, 0.4f)     // green — this is what will be "spent"
                    : new Color(0.7f, 0.25f, 0.25f);    // red — can't afford

                float costWidth = width * costRatio;

                if (costWidth > 0)
                {
                    painter.fillColor = costColor;
                    DrawRect(painter, 0, 0, costWidth, height);
                }

                // If can't afford, the cost exceeds the bar — fill entire bar red
                if (!canAfford)
                {
                    painter.fillColor = costColor;
                    DrawRect(painter, 0, 0, width, height);
                }
            }
        }

        private static void DrawRect(Painter2D painter, float x, float y, float w, float h)
        {
            painter.BeginPath();
            painter.MoveTo(new Vector2(x, y));
            painter.LineTo(new Vector2(x + w, y));
            painter.LineTo(new Vector2(x + w, y + h));
            painter.LineTo(new Vector2(x, y + h));
            painter.ClosePath();
            painter.Fill();
        }

        private static string FormatCredits(float credits)
        {
            if (credits < 0.1f) return "< 1 credits";
            return credits.ToString("N0") + " credits";
        }
    }
}
#endif
