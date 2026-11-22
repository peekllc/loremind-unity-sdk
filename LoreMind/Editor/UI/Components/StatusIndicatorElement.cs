using UnityEngine.UIElements;

namespace Peek.LoreMind.Editor.UI
{
    /// <summary>
    /// Status level for StatusIndicatorElement.
    /// </summary>
    public enum StatusLevel
    {
        Active,
        Warning,
        Error,
        Inactive
    }

    /// <summary>
    /// Colored dot + text label element.
    /// </summary>
    public class StatusIndicatorElement : VisualElement
    {
        private readonly VisualElement _dot;
        private readonly Label _label;

        public string Label
        {
            get => _label.text;
            set => _label.text = value;
        }

        public StatusIndicatorElement() : this("") { }

        public StatusIndicatorElement(string label)
        {
            AddToClassList("lm-status-indicator");

            _dot = new VisualElement();
            _dot.AddToClassList("lm-status-indicator__dot");
            _dot.AddToClassList("lm-status-indicator__dot--inactive");
            Add(_dot);

            _label = new Label(label);
            _label.AddToClassList("lm-status-indicator__label");
            _label.AddToClassList("lm-status-indicator__label--inactive");
            Add(_label);
        }

        /// <summary>
        /// Set the status level and optionally update the text.
        /// </summary>
        public void SetStatus(StatusLevel level, string text = null)
        {
            // Remove all dot state classes
            _dot.RemoveFromClassList("lm-status-indicator__dot--active");
            _dot.RemoveFromClassList("lm-status-indicator__dot--warning");
            _dot.RemoveFromClassList("lm-status-indicator__dot--error");
            _dot.RemoveFromClassList("lm-status-indicator__dot--inactive");

            // Remove all label state classes
            _label.RemoveFromClassList("lm-status-indicator__label--active");
            _label.RemoveFromClassList("lm-status-indicator__label--warning");
            _label.RemoveFromClassList("lm-status-indicator__label--error");
            _label.RemoveFromClassList("lm-status-indicator__label--inactive");

            string suffix = level switch
            {
                StatusLevel.Active => "active",
                StatusLevel.Warning => "warning",
                StatusLevel.Error => "error",
                _ => "inactive"
            };

            _dot.AddToClassList($"lm-status-indicator__dot--{suffix}");
            _label.AddToClassList($"lm-status-indicator__label--{suffix}");

            if (text != null)
                _label.text = text;
        }
    }
}
