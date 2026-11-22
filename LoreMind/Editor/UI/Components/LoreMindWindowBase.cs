using UnityEditor;
using UnityEngine.UIElements;

namespace Peek.LoreMind.Editor.UI
{
    /// <summary>
    /// Base class for all LoreMind EditorWindows using UI Toolkit.
    /// </summary>
    public abstract class LoreMindWindowBase : EditorWindow
    {
        protected virtual void CreateGUI()
        {
            LoreMindEditorResources.ApplyWindowStyles(rootVisualElement);
            BuildWindowUI(rootVisualElement);
        }

        /// <summary>
        /// Subclasses populate the root VisualElement here.
        /// </summary>
        protected abstract void BuildWindowUI(VisualElement root);

        protected static string GetSiteBaseUrl() => LoreMindEditorBase.GetSiteBaseUrl();

        protected static string TruncateForDisplay(string text, int maxLength) =>
            LoreMindEditorBase.TruncateForDisplay(text, maxLength);
    }
}
