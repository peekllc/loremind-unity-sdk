using System;
using UnityEditor;
using Peek.LoreMind.Cloud;
using UnityEngine;
using UnityEngine.UIElements;

namespace Peek.LoreMind.Editor.UI
{
    /// <summary>
    /// Base class for all LoreMind CustomEditors using UI Toolkit.
    /// Provides shared stylesheet loading, utility methods, and play-mode scheduling.
    /// </summary>
    public abstract class LoreMindEditorBase : UnityEditor.Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            LoreMindEditorResources.ApplyInspectorStyles(root);
            BuildInspectorUI(root);
            return root;
        }

        /// <summary>
        /// Subclasses populate the root VisualElement here.
        /// </summary>
        protected abstract void BuildInspectorUI(VisualElement root);

        /// <summary>
        /// Creates a StatusIndicatorElement.
        /// </summary>
        protected StatusIndicatorElement CreateStatusIndicator(string label = "")
        {
            return new StatusIndicatorElement(label);
        }

        /// <summary>
        /// Creates a SectionBox with optional title and help text.
        /// </summary>
        protected SectionBox CreateSectionBox(string title = null, string helpText = null, bool foldable = false)
        {
            return new SectionBox(title, helpText, foldable);
        }

        /// <summary>
        /// Schedules periodic UI updates (replacement for Repaint() in play mode).
        /// </summary>
        protected IVisualElementScheduledItem SchedulePlayModeUpdate(
            VisualElement element, Action callback, long intervalMs = 200)
        {
            return element.schedule.Execute(callback).Every(intervalMs);
        }

        /// <summary>
        /// Gets the LoreMind dashboard base URL.
        /// </summary>
        public static string GetSiteBaseUrl()
        {
            // Validated: only https (or http to localhost) overrides are ever opened
            return LoreMindUrlPolicy.SiteBaseUrl(LoreMindProjectSettings.Instance?.cloudBaseUrl, allowLoopbackHttp: true);
        }

        /// <summary>
        /// Truncates text for display.
        /// </summary>
        public static string TruncateForDisplay(string text, int maxLength)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= maxLength)
                return text ?? "";
            return text.Substring(0, maxLength) + "...";
        }

        /// <summary>
        /// Ensures an EditorApiClient is created with current settings.
        /// </summary>
        protected EditorApiClient EnsureEditorApiClient(ref EditorApiClient client)
        {
            // One shared factory: validated base URL (GetBaseUrl), never a raw override
            if (client == null)
                client = LoreMindEditorClients.CreateEditorApiClient(LoreMindProjectSettings.Instance);
            return client;
        }
    }
}
