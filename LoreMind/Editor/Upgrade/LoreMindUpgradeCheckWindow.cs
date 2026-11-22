#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Peek.LoreMind.Core;
using Peek.LoreMind.Editor.UI;

namespace Peek.LoreMind.Editor
{
    /// <summary>
    /// Shows the upgrade check: what it changed and what to look at. Opens on its own
    /// once after the SDK is updated in a project, when there is something to show, and
    /// from Control Panel > Settings > Run Upgrade Check.
    /// </summary>
    public class LoreMindUpgradeCheckWindow : LoreMindWindowBase
    {
        private const string WindowTitle = "LoreMind Upgrade Check";

        // Serialized so the report survives the script reload that a new scripting define causes
        [SerializeField] private LoreMindUpgradeCheck.Report _report;

        // The report for a window being opened (CreateGUI may run inside GetWindow)
        private static LoreMindUpgradeCheck.Report s_pendingReport;

        [InitializeOnLoadMethod]
        private static void RunOnceAfterUpdate()
        {
            // No windows or project changes in batch mode (command-line builds, test runs)
            // https://docs.unity3d.com/ScriptReference/Application-isBatchMode.html
            if (Application.isBatchMode)
                return;

            EditorApplication.delayCall += () =>
            {
                // A project without a settings asset is new: it has nothing to upgrade
                if (AssetDatabase.LoadAssetAtPath<LoreMindProjectSettings>(LoreMindProjectSettings.SettingsAssetPath) == null)
                    return;

                var settings = LoreMindProjectSettings.Instance;
                if (settings == null ||
                    !LoreMindUpgradeCheck.ShouldRunAutomatically(settings.UpgradeCheckedVersion, LoreMindVersion.Current, Application.isBatchMode))
                    return;

                var report = LoreMindUpgradeCheck.Run(LoreMindUpgradeCheck.ForThisProject());
                if (report.HasAnything)
                    Open(report);
                else
                    Debug.Log($"[LoreMind] Updated to {LoreMindVersion.Current}. The upgrade check found nothing to change.");
            };
        }

        /// <summary>Runs the check again and shows the result.</summary>
        public static void RunAndShow()
        {
            Open(LoreMindUpgradeCheck.Run(LoreMindUpgradeCheck.ForThisProject()));
        }

        private static void Open(LoreMindUpgradeCheck.Report report)
        {
            s_pendingReport = report;
            var window = GetWindow<LoreMindUpgradeCheckWindow>(WindowTitle);
            window.minSize = new Vector2(480, 420);
            if (s_pendingReport != null)
            {
                // The window already existed, so CreateGUI did not run
                window._report = s_pendingReport;
                s_pendingReport = null;
                window.Rebuild();
            }
            window.Show();
        }

        protected override void BuildWindowUI(VisualElement root)
        {
            // Built more than once (CreateGUI, Rebuild): start from an empty window each time
            root.Clear();

            if (s_pendingReport != null)
            {
                _report = s_pendingReport;
                s_pendingReport = null;
            }
            if (_report == null)
                _report = LoreMindUpgradeCheck.Run(LoreMindUpgradeCheck.ForThisProject());

            var scroll = new ScrollView();
            scroll.AddToClassList("lm-window-content");
            root.Add(scroll);

            var title = new Label(WindowTitle);
            title.AddToClassList("lm-header--window");
            scroll.Add(title);

            var subtitle = new Label($"LoreMind {LoreMindVersion.Current}");
            subtitle.AddToClassList("lm-text-secondary");
            subtitle.AddToClassList("lm-mb-md");
            scroll.Add(subtitle);

            if (!_report.HasAnything)
            {
                var done = new SectionBox();
                var status = new StatusIndicatorElement();
                status.SetStatus(StatusLevel.Active, "Nothing to change. Your project is ready.");
                done.Add(status);
                scroll.Add(done);
            }

            AddChanges(scroll);
            AddTransport(scroll);
            AddUrls(scroll);
            AddApiKey(scroll);
            AddTaggedNpcs(scroll);
            AddUnreadable(scroll);

            var again = new Button(() =>
            {
                _report = LoreMindUpgradeCheck.Run(LoreMindUpgradeCheck.ForThisProject());
                Rebuild();
            }) { text = "Run Again" };
            again.AddToClassList("lm-btn");
            again.AddToClassList("lm-mt-md");
            scroll.Add(again);
        }

        private void Rebuild()
        {
            BuildWindowUI(rootVisualElement);
        }

        private void AddChanges(VisualElement parent)
        {
            if (_report.Changes.Count == 0)
                return;

            var section = Section(parent, "Changed for you", StatusLevel.Active, "Done");
            foreach (string change in _report.Changes)
                section.Add(Text(change));
        }

        private void AddTransport(VisualElement parent)
        {
            if (!_report.HasTransportFinding)
                return;

            var section = Section(parent, "Game builds", StatusLevel.Warning, "Action needed before you build");
            section.Add(Text(_report.Transport.Message));

            var row = Row();
            if (_report.Transport.CanSwitchToCustomBackend)
            {
                row.Add(ActionButton("Switch to CustomBackend", () =>
                {
                    string change = LoreMindUpgradeCheck.SwitchToCustomBackend(LoreMindProjectSettings.Instance);
                    _report = LoreMindUpgradeCheck.Run(LoreMindUpgradeCheck.ForThisProject());
                    _report.Changes.Add(change);
                    Rebuild();
                }, primary: true));
            }
            row.Add(ActionButton("Open Control Panel", LoreMindControlPanel.ShowProjectTab));
            section.Add(row);
        }

        private void AddUrls(VisualElement parent)
        {
            if (_report.UrlProblems.Count == 0)
                return;

            var section = Section(parent, "Backend URLs", StatusLevel.Error, "Not allowed");
            foreach (string problem in _report.UrlProblems)
                section.Add(Text(problem));
            section.Add(ActionButton("Open Control Panel", LoreMindControlPanel.ShowProjectTab));
        }

        private void AddApiKey(VisualElement parent)
        {
            if (!_report.MissingApiKey)
                return;

            var section = Section(parent, "API key", StatusLevel.Warning, "Not set in this project");
            section.Add(Text("API keys are saved per project. Enter yours in the Control Panel's Project tab."));
            section.Add(ActionButton("Open Control Panel", LoreMindControlPanel.ShowProjectTab));
        }

        private void AddTaggedNpcs(VisualElement parent)
        {
            if (_report.TaggedNpcs.Count == 0)
                return;

            var section = Section(parent, "NPCs with Active Knowledge Tags", StatusLevel.Warning, "Please check");
            section.Add(Text(
                "These NPCs answer only from the lore that has these tags. Check that each tag exists on the " +
                "NPC's Entity Mind, or clear the list to use all of its lore."));

            foreach (var npc in _report.TaggedNpcs)
            {
                var row = Row();
                row.AddToClassList("lm-row--spread");
                row.AddToClassList("lm-mt-sm");

                string tags = npc.Tags.Length > 0
                    ? string.Join(", ", System.Array.ConvertAll(npc.Tags, t => string.IsNullOrWhiteSpace(t) ? "(blank)" : t))
                    : "(set on the prefab)";
                string line = $"{npc.ObjectName} in {npc.AssetPath}\nTags: {tags}";
                if (npc.HasBlankTag)
                    line += "\nHas a blank tag: remove it, or the NPC can't answer.";

                var label = Text(line);
                label.AddToClassList("lm-grow");
                row.Add(label);

                string path = npc.AssetPath;
                row.Add(ActionButton("Open", () =>
                {
                    var asset = AssetDatabase.LoadMainAssetAtPath(path);
                    if (asset != null)
                        AssetDatabase.OpenAsset(asset);
                }, mini: true));
                section.Add(row);
            }
        }

        private void AddUnreadable(VisualElement parent)
        {
            if (_report.UnreadableAssets.Count == 0)
                return;

            var section = Section(parent, "Not checked", StatusLevel.Inactive, "Saved in binary format");
            section.Add(Text("These scenes and prefabs aren't saved as text, so they weren't checked for Active Knowledge Tags:"));
            foreach (string path in _report.UnreadableAssets)
                section.Add(Text(path));
        }

        private static SectionBox Section(VisualElement parent, string title, StatusLevel level, string status)
        {
            var section = new SectionBox(title);
            section.AddToClassList("lm-mb-md");
            var indicator = new StatusIndicatorElement();
            indicator.SetStatus(level, status);
            indicator.AddToClassList("lm-mb-sm");
            section.Add(indicator);
            parent.Add(section);
            return section;
        }

        private static Label Text(string text)
        {
            var label = new Label(text);
            label.AddToClassList("lm-text-wrap");
            return label;
        }

        private static VisualElement Row()
        {
            var row = new VisualElement();
            row.AddToClassList("lm-row");
            row.AddToClassList("lm-mt-sm");
            return row;
        }

        private static Button ActionButton(string text, System.Action onClick, bool primary = false, bool mini = false)
        {
            var button = new Button(onClick) { text = text };
            button.AddToClassList("lm-btn");
            if (primary) button.AddToClassList("lm-btn--primary");
            if (mini) button.AddToClassList("lm-btn--mini");
            button.AddToClassList("lm-mr-sm");
            return button;
        }
    }
}
#endif
