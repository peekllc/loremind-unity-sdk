using UnityEditor;
using UnityEngine.UIElements;

namespace Peek.LoreMind.Editor.UI
{
    /// <summary>
    /// A titled, optionally-foldable section with helpbox styling.
    /// </summary>
    public class SectionBox : VisualElement
    {
        private readonly Foldout _foldout;
        private readonly VisualElement _contentContainer;

        public override VisualElement contentContainer =>
            _foldout != null ? _foldout.contentContainer : _contentContainer;

        public SectionBox(string title = null, string helpText = null,
            bool foldable = false, string variant = null)
        {
            // Foldable sections rely on the foldout for grouping, so skip section-box class
            if (!foldable)
                AddToClassList("lm-section-box");
            if (!string.IsNullOrEmpty(variant))
                AddToClassList($"lm-section-box--{variant}");

            if (foldable && !string.IsNullOrEmpty(title))
            {
                _foldout = new Foldout { text = title, value = true };
                _foldout.AddToClassList("lm-foldout-header");
                hierarchy.Add(_foldout);
            }
            else
            {
                if (!string.IsNullOrEmpty(title))
                {
                    var header = new Label(title);
                    header.AddToClassList("lm-header--section");
                    hierarchy.Add(header);
                }
                _contentContainer = new VisualElement();
                hierarchy.Add(_contentContainer);
            }

            if (!string.IsNullOrEmpty(helpText))
            {
                contentContainer.Add(new HelpBox(helpText, HelpBoxMessageType.None));
            }
        }
    }
}
