#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using System.IO.Compression;
using Peek.LoreMind;
using Peek.LoreMind.Cloud.Data;
using Peek.LoreMind.Core;
using Peek.LoreMind.Editor;
using Peek.LoreMind.Editor.UI;

namespace Peek.LoreMind.Editor.Scanner
{
    /// <summary>
    /// 4-step wizard EditorWindow for the LoreMind Lore Scanner.
    /// Steps: Configure → Files → Review → Track
    /// </summary>
    public class LoreMindScannerWindow : LoreMindWindowBase
    {
        #region Constants

        private const float POLL_INTERVAL = 3f;

        private const string PREF_GENRE = "LoreMind_Scanner_Genre";
        private const string PREF_SETTING_DESC = "LoreMind_Scanner_SettingDesc";
        private const string PREF_INCLUDE_CS = "LoreMind_Scanner_IncludeCS";
        private const string PREF_CUSTOM_EXCLUSIONS = "LoreMind_Scanner_CustomExclusions";
        private const string PREF_ACTIVE_JOB_ID = "LoreMind_Scanner_ActiveJobId";
        private const string PREF_HAS_COMPLETED_SCAN = "LoreMind_Scanner_HasCompletedScan";
        private const string PREF_EXCLUSION_TOGGLES = "LoreMind_Scanner_ExclusionToggles";
        private const string PREF_PRIVACY_MIGRATION = "LoreMind_Scanner_PrivacyMigrationV1";

        private static readonly string[] StepLabels = { "1. Configure", "2. Files", "3. Review", "4. Track" };

        #endregion

        #region Wizard Enum

        private enum ScannerStep { Configure, Files, Review, Track }

        #endregion

        #region State (serialized to survive domain reloads)

        [SerializeField] private ScannerStep _currentStep;

        // Discovery
        [SerializeField] private List<DiscoveredFile> _discoveredFiles = new List<DiscoveredFile>();
        [SerializeField] private bool _hasDiscovered;
        [SerializeField] private int _skippedSensitiveCount;

        // Estimation
        [SerializeField] private ScanEstimateResponse _estimate;
        private bool _isEstimating;

        // Upload
        private bool _isUploading;
        [SerializeField] private string _uploadError;
        [SerializeField] private string _activeJobId;

        // Job polling
        [SerializeField] private ScanJobStatusResponse _jobStatus;
        private bool _isPolling;

        // Rescan
        [SerializeField] private ScanRescanResponse _rescanResult;
        private bool _isRescanning;
        [SerializeField] private bool _hasCompletedScan;

        // Game context
        [SerializeField] private string _genre = "";
        [SerializeField] private string _settingDescription = "";

        // Discovery options
        [SerializeField] private bool _includeCSFiles;
        [SerializeField] private string _customExclusionPaths = "";
        [SerializeField] private bool[] _defaultExclusionToggles;

        #endregion

        #region UI Elements

        // Layout zones
        private ScrollView _contentScroll;
        private VisualElement _contentArea;
        private StatusIndicatorElement _statusIndicator;

        // Step containers
        private VisualElement _stepConfigure;
        private VisualElement _stepFiles;
        private VisualElement _stepReview;
        private VisualElement _stepTrack;

        // Step bar
        private VisualElement _stepBar;
        private Label[] _stepBarLabels;

        // Footer
        private VisualElement _footer;
        private Button _backBtn;
        private Button _primaryBtn;

        // Configure step
        private TextField _genreField;
        private TextField _settingField;

        // Files step — rescan notice
        private VisualElement _rescanNotice;
        private Button _rescanBtn;
        private VisualElement _rescanResultContainer;
        private HelpBox _rescanResultBox;

        // Files step — sources & list
        private Label _fileSummaryLabel;
        private HelpBox _noFilesBox;
        private Toggle _csToggle;
        private Toggle[] _exclusionToggles;
        private TextField _customExclusionsField;
        private VisualElement _categoryToolbar;
        private ScrollView _fileListScroll;
        private VisualElement _fileListContainer;
        private HelpBox _estimateError;
        private Label _noSelectionHint;

        // Review step
        private Label _reviewSummaryLabel;
        private CreditBarElement _creditBar;
        private HelpBox _cantAffordBox;
        private HelpBox _uploadErrorBox;

        // Track step
        private ProgressBar _progressBar;
        private Label _progressDetail;
        private HelpBox _jobCompleteBox;
        private HelpBox _jobFailedBox;
        private Label _pollingLabel;

        // Scheduling
        private IVisualElementScheduledItem _pollSchedule;

        #endregion

        #region Window Lifecycle

        [MenuItem("Window/LoreMind/Lore Scanner", priority = 200)]
        public static void ShowWindow()
        {
            var window = GetWindow<LoreMindScannerWindow>("Lore Scanner");
            window.minSize = new Vector2(500, 600);
            window.Show();
        }

        protected override void CreateGUI()
        {
            LoreMindEditorResources.ApplyScannerStyles(rootVisualElement);
            BuildWindowUI(rootVisualElement);
        }

        protected override void BuildWindowUI(VisualElement root)
        {
            // After domain reload, serialized fields are already populated.
            // Only load prefs on first open (when genre is still default empty).
            if (!_hasDiscovered && string.IsNullOrEmpty(_activeJobId))
            {
                LoadPrefs();
                _currentStep = DetermineInitialStep();
            }
            root.style.flexGrow = 1;

            BuildHeader(root);
            BuildStepBar(root);

            _contentScroll = new ScrollView(ScrollViewMode.Vertical);
            _contentScroll.style.flexGrow = 1;
            root.Add(_contentScroll);

            _contentArea = new VisualElement();
            _contentArea.AddToClassList("lm-window-content");
            _contentScroll.Add(_contentArea);

            BuildStepConfigure();
            BuildStepFiles();
            BuildStepReview();
            BuildStepTrack();

            BuildFooter(root);

            // Rebuild dynamic UI from serialized state (after domain reload)
            if (_hasDiscovered && _discoveredFiles.Count > 0)
            {
                RebuildFileList();
                UpdateFileSummary();
            }

            NavigateToStep(_currentStep);
            _pollSchedule = _contentArea.schedule.Execute(PollJobStatus).Every((long)(POLL_INTERVAL * 1000));
        }

        private void OnDestroy()
        {
            _pollSchedule?.Pause();
        }

        private ScannerStep DetermineInitialStep()
        {
            if (_activeJobId != null)
                return ScannerStep.Track;
            if (_hasCompletedScan)
                return ScannerStep.Files;
            return ScannerStep.Configure;
        }

        #endregion

        #region Header, Step Bar, Footer

        private void BuildHeader(VisualElement root)
        {
            var header = new VisualElement();
            header.AddToClassList("lm-scanner-header");

            var title = new Label("Lore Scanner");
            title.AddToClassList("lm-header--window");
            header.Add(title);

            _statusIndicator = new StatusIndicatorElement();
            header.Add(_statusIndicator);
            UpdateStatusIndicator();

            root.Add(header);
        }

        private void BuildStepBar(VisualElement root)
        {
            _stepBar = new VisualElement();
            _stepBar.AddToClassList("lm-scanner-step-bar");

            _stepBarLabels = new Label[StepLabels.Length];
            for (int i = 0; i < StepLabels.Length; i++)
            {
                if (i > 0)
                {
                    var chevron = new Label("\u203a");
                    chevron.AddToClassList("lm-scanner-step-bar__chevron");
                    _stepBar.Add(chevron);
                }

                int stepIndex = i;
                var label = new Label(StepLabels[i]);
                label.AddToClassList("lm-scanner-step-bar__item");
                label.RegisterCallback<ClickEvent>(_ => OnStepBarClicked(stepIndex));
                _stepBarLabels[i] = label;
                _stepBar.Add(label);
            }

            root.Add(_stepBar);
        }

        private void BuildFooter(VisualElement root)
        {
            _footer = new VisualElement();
            _footer.AddToClassList("lm-scanner-footer");

            _backBtn = new Button(OnBackClicked) { text = "\u2190 Back" };
            _footer.Add(_backBtn);

            var spacer = new VisualElement();
            spacer.style.flexGrow = 1;
            _footer.Add(spacer);

            _primaryBtn = new Button(OnPrimaryClicked) { text = "Next" };
            _primaryBtn.AddToClassList("lm-btn--primary");
            _primaryBtn.AddToClassList("lm-btn--large");
            _footer.Add(_primaryBtn);

            root.Add(_footer);
        }

        #endregion

        #region Status Indicator

        private void UpdateStatusIndicator()
        {
            var settings = LoreMindProjectSettings.Instance;
            if (settings == null || !settings.IsEditorConfigured)
            {
                _statusIndicator.SetStatus(StatusLevel.Error, "Editor API key not configured");
                return;
            }

            if (_activeJobId != null && _jobStatus != null)
            {
                string status = _jobStatus.status;
                if (status == "PROCESSING" || status == "QUEUED")
                    _statusIndicator.SetStatus(StatusLevel.Warning, $"Scan {status.ToLowerInvariant()}");
                else if (status == "COMPLETED")
                    _statusIndicator.SetStatus(StatusLevel.Active, "Scan complete");
                else if (status == "FAILED")
                    _statusIndicator.SetStatus(StatusLevel.Error, "Scan failed");
                else
                    _statusIndicator.SetStatus(StatusLevel.Active, "Connected");
            }
            else
            {
                _statusIndicator.SetStatus(StatusLevel.Active, "Connected");
            }
        }

        #endregion

        #region Step Builders

        private void BuildStepConfigure()
        {
            _stepConfigure = new VisualElement();

            // Welcome
            var welcomeBox = new HelpBox(
                "Build your NPC knowledge library automatically. Point the scanner at your " +
                "game files and AI will discover and extract lore \u2014 characters, locations, " +
                "factions, history \u2014 into structured documents your NPCs can reference.",
                HelpBoxMessageType.Info);
            _stepConfigure.Add(welcomeBox);

            // How it works foldout
            var howItWorks = new SectionBox("How does it work?", foldable: true);
            howItWorks.Q<Foldout>().value = false;
            howItWorks.AddToClassList("lm-mt-md");
            AddHowItWorksStep(howItWorks, "1. Discover",
                "Scan your project or import external files (design docs, exported databases, wiki dumps).");
            AddHowItWorksStep(howItWorks, "2. Upload",
                "Selected files are uploaded to LoreMind and processed by an AI agent. It reads your content, understands the formats, and extracts structured lore.");
            AddHowItWorksStep(howItWorks, "3. Review",
                "AI structures what it found into lore documents. You review and approve on the web dashboard.");
            AddHowItWorksStep(howItWorks, "4. Done",
                "Approved lore is committed to your library. NPCs can reference it immediately.");
            _stepConfigure.Add(howItWorks);

            // What kind of lore foldout
            var whatWeFind = new SectionBox("What kind of lore does it find?", foldable: true);
            whatWeFind.Q<Foldout>().value = false;

            var loreList = new Label(
                "Characters & relationships  \u2022  Locations & geography  \u2022  History & timelines\n" +
                "Factions & politics  \u2022  Quests & story arcs  \u2022  Items & artifacts\n" +
                "Magic systems  \u2022  Cultural traditions  \u2022  Mythology & legends");
            loreList.AddToClassList("lm-scanner-lore-list");
            loreList.AddToClassList("lm-text-wrap");
            whatWeFind.Add(loreList);

            var loreHint = new Label(
                "The AI distinguishes narrative content from game mechanics, " +
                "UI strings, and technical config automatically.");
            loreHint.AddToClassList("lm-text-secondary");
            loreHint.AddToClassList("lm-text-wrap");
            whatWeFind.Add(loreHint);
            _stepConfigure.Add(whatWeFind);

            // About Your Game
            var gameSection = new SectionBox("About Your Game");
            gameSection.AddToClassList("lm-mt-lg");

            _genreField = new TextField("Genre") { value = _genre };
            _genreField.AddToClassList("lm-scanner-field");
            _genreField.RegisterValueChangedCallback(evt =>
            {
                _genre = evt.newValue;
                LoreMindEditorPrefs.SetString(PREF_GENRE, _genre);
            });
            gameSection.Add(_genreField);

            var genreHint = new Label("e.g. Dark Fantasy RPG, Sci-fi Survival, Historical Strategy");
            genreHint.AddToClassList("lm-text-secondary");
            genreHint.AddToClassList("lm-scanner-hint");
            gameSection.Add(genreHint);

            _settingField = new TextField("World & Setting") { value = _settingDescription, multiline = true };
            _settingField.AddToClassList("lm-scanner-field");
            _settingField.AddToClassList("lm-mt-lg");
            var settingInput = _settingField.Q(className: "unity-base-field__input");
            if (settingInput != null) settingInput.style.minHeight = 60;
            _settingField.RegisterValueChangedCallback(evt =>
            {
                _settingDescription = evt.newValue;
                LoreMindEditorPrefs.SetString(PREF_SETTING_DESC, _settingDescription);
            });
            gameSection.Add(_settingField);

            var settingHint = new Label(
                "e.g. A dying kingdom where three factions compete for ancient artifacts. " +
                "Magic is feared by common folk but wielded by a secret order.");
            settingHint.AddToClassList("lm-text-secondary");
            settingHint.AddToClassList("lm-text-wrap");
            settingHint.AddToClassList("lm-scanner-hint");
            gameSection.Add(settingHint);

            var contextHint = new Label("Helps the AI identify lore more accurately in your files.");
            contextHint.AddToClassList("lm-text-secondary");
            contextHint.AddToClassList("lm-mt-md");
            gameSection.Add(contextHint);

            _stepConfigure.Add(gameSection);
            _contentArea.Add(_stepConfigure);
        }

        private void BuildStepFiles()
        {
            _stepFiles = new VisualElement();

            // Rescan notice bar (visible only if _hasCompletedScan)
            _rescanNotice = new VisualElement();
            _rescanNotice.AddToClassList("lm-scanner-rescan-bar");

            var rescanLabel = new Label("Previous scan detected. Check for changes to update your lore library.");
            rescanLabel.AddToClassList("lm-text-secondary");
            rescanLabel.AddToClassList("lm-text-wrap");
            rescanLabel.style.flexGrow = 1;
            _rescanNotice.Add(rescanLabel);

            _rescanBtn = new Button(RunRescan) { text = "Check for Changes" };
            _rescanBtn.AddToClassList("lm-btn--mini");
            _rescanBtn.style.flexShrink = 0;
            _rescanNotice.Add(_rescanBtn);

            _stepFiles.Add(_rescanNotice);

            _rescanResultContainer = new VisualElement();
            _rescanResultContainer.AddToClassList("lm-scanner-rescan-result");
            _rescanResultContainer.AddToClassList("lm-hidden");

            _rescanResultBox = new HelpBox("", HelpBoxMessageType.Info);
            _rescanResultContainer.Add(_rescanResultBox);

            var dismissRescanBtn = new Button(() => DismissRescanResult()) { text = "\u2715" };
            dismissRescanBtn.AddToClassList("lm-scanner-rescan-result__dismiss");
            dismissRescanBtn.tooltip = "Dismiss";
            _rescanResultContainer.Add(dismissRescanBtn);

            _stepFiles.Add(_rescanResultContainer);

            // File Sources section
            var sourcesSection = new SectionBox("File Sources");

            var formatsLabel = new Label("Scans for:  .ink  .yarn  .tw  .json  .csv  .xml  .txt  .md  .asset");
            formatsLabel.AddToClassList("lm-scanner-formats");
            sourcesSection.Add(formatsLabel);

            var btnRow = new VisualElement();
            btnRow.AddToClassList("lm-row");
            btnRow.AddToClassList("lm-mt-sm");

            var discoverBtn = new Button(RunDiscovery) { text = "Discover Project Files" };
            discoverBtn.AddToClassList("lm-btn--large");
            discoverBtn.AddToClassList("lm-mr-sm");
            btnRow.Add(discoverBtn);

            var importBtn = new Button(AddExternalFiles) { text = "Import External Files\u2026" };
            importBtn.AddToClassList("lm-btn--large");
            btnRow.Add(importBtn);

            sourcesSection.Add(btnRow);

            var importHint = new Label(
                "Import: lore databases, design docs, exported CSVs, wiki content \u2014 " +
                "anything with lore, even outside your Unity project.");
            importHint.AddToClassList("lm-text-secondary");
            importHint.AddToClassList("lm-text-wrap");
            importHint.AddToClassList("lm-mt-sm");
            sourcesSection.Add(importHint);

            // Discovery options foldout
            var optionsFoldout = new SectionBox("Discovery Options", foldable: true);
            optionsFoldout.Q<Foldout>().value = true;
            optionsFoldout.AddToClassList("lm-mt-md");

            _csToggle = new Toggle("Include C# Scripts") { value = _includeCSFiles };
            _csToggle.RegisterValueChangedCallback(evt =>
            {
                _includeCSFiles = evt.newValue;
                LoreMindEditorPrefs.SetBool(PREF_INCLUDE_CS, _includeCSFiles);
            });
            optionsFoldout.Add(_csToggle);

            var excludedHeader = new Label("Excluded Directories");
            excludedHeader.AddToClassList("lm-header--subsection");
            excludedHeader.AddToClassList("lm-mt-md");
            optionsFoldout.Add(excludedHeader);

            _exclusionToggles = new Toggle[FileDiscovery.DefaultExcludedPaths.Length];
            for (int i = 0; i < FileDiscovery.DefaultExcludedPaths.Length; i++)
            {
                int idx = i;
                _exclusionToggles[i] = new Toggle(FileDiscovery.DefaultExcludedPaths[i])
                {
                    value = _defaultExclusionToggles[i]
                };
                _exclusionToggles[i].RegisterValueChangedCallback(evt =>
                {
                    _defaultExclusionToggles[idx] = evt.newValue;
                    SaveExclusionToggles();
                });
                optionsFoldout.Add(_exclusionToggles[i]);
            }

            var customLabel = new Label("Additional Exclusions");
            customLabel.AddToClassList("lm-header--subsection");
            customLabel.AddToClassList("lm-mt-md");
            optionsFoldout.Add(customLabel);

            var customHint = new Label("One path per line, relative to project root.");
            customHint.AddToClassList("lm-text-secondary");
            optionsFoldout.Add(customHint);

            _customExclusionsField = new TextField { value = _customExclusionPaths, multiline = true };
            _customExclusionsField.AddToClassList("lm-scanner-field");
            var exclusionsInput = _customExclusionsField.Q(className: "unity-base-field__input");
            if (exclusionsInput != null) exclusionsInput.style.minHeight = 44;
            _customExclusionsField.RegisterValueChangedCallback(evt =>
            {
                _customExclusionPaths = evt.newValue;
                LoreMindEditorPrefs.SetString(PREF_CUSTOM_EXCLUSIONS, _customExclusionPaths);
            });
            optionsFoldout.Add(_customExclusionsField);

            sourcesSection.Add(optionsFoldout);

            // File summary
            _fileSummaryLabel = new Label();
            _fileSummaryLabel.AddToClassList("lm-text-secondary");
            _fileSummaryLabel.AddToClassList("lm-mt-sm");
            _fileSummaryLabel.AddToClassList("lm-hidden");
            sourcesSection.Add(_fileSummaryLabel);

            _noFilesBox = new HelpBox(
                "No lore files found in your project. This is normal for new projects " +
                "or projects where lore lives outside Unity.\n\n" +
                "Use \"Import External Files\" to add design documents, exported " +
                "databases, dialogue scripts, or any files that contain your game's lore.",
                HelpBoxMessageType.Info);
            _noFilesBox.AddToClassList("lm-mt-sm");
            _noFilesBox.AddToClassList("lm-hidden");
            sourcesSection.Add(_noFilesBox);

            _stepFiles.Add(sourcesSection);

            var filesPrivacyHint = new Label(
                "Selected files are uploaded to LoreMind and processed by AI. " +
                "Original files are deleted after processing \u2014 only extracted lore is kept.");
            filesPrivacyHint.AddToClassList("lm-text-secondary");
            filesPrivacyHint.AddToClassList("lm-text-wrap");
            filesPrivacyHint.AddToClassList("lm-mt-sm");
            _stepFiles.Add(filesPrivacyHint);

            // Estimate error (shown if estimate failed)
            _estimateError = new HelpBox("", HelpBoxMessageType.Error);
            _estimateError.AddToClassList("lm-mt-sm");
            _estimateError.AddToClassList("lm-hidden");
            _stepFiles.Add(_estimateError);

            // Discovered Files section
            _fileListContainer = new VisualElement();

            var fileListSection = new SectionBox("Discovered Files");
            fileListSection.AddToClassList("lm-mt-md");

            // Category filter toolbar (rebuilt dynamically)
            _categoryToolbar = new VisualElement();
            _categoryToolbar.AddToClassList("lm-scanner-category-toolbar");
            fileListSection.Add(_categoryToolbar);

            var toolbar = new VisualElement();
            toolbar.AddToClassList("lm-row");
            toolbar.AddToClassList("lm-mt-sm");

            var selectAllBtn = new Button(() => SetAllSelected(true)) { text = "Select All" };
            selectAllBtn.AddToClassList("lm-btn--mini");
            selectAllBtn.AddToClassList("lm-mr-sm");
            toolbar.Add(selectAllBtn);

            var deselectAllBtn = new Button(() => SetAllSelected(false)) { text = "Deselect All" };
            deselectAllBtn.AddToClassList("lm-btn--mini");
            toolbar.Add(deselectAllBtn);

            fileListSection.Add(toolbar);

            _fileListScroll = new ScrollView(ScrollViewMode.Vertical);
            _fileListScroll.AddToClassList("lm-scanner-file-list");
            _fileListScroll.AddToClassList("lm-mt-sm");
            fileListSection.Add(_fileListScroll);

            _noSelectionHint = new Label("Select files to include in the scan.");
            _noSelectionHint.AddToClassList("lm-text-secondary");
            _noSelectionHint.AddToClassList("lm-text-wrap");
            _noSelectionHint.AddToClassList("lm-mt-sm");
            _noSelectionHint.AddToClassList("lm-hidden");
            fileListSection.Add(_noSelectionHint);

            _fileListContainer.Add(fileListSection);
            _stepFiles.Add(_fileListContainer);

            _contentArea.Add(_stepFiles);
        }

        private void BuildStepReview()
        {
            _stepReview = new VisualElement();

            _reviewSummaryLabel = new Label();
            _reviewSummaryLabel.AddToClassList("lm-mb-sm");
            _stepReview.Add(_reviewSummaryLabel);

            _creditBar = new CreditBarElement();
            _creditBar.AddToClassList("lm-mt-md");
            _stepReview.Add(_creditBar);

            var disclaimer = new Label(
                "Estimated credits are reserved upfront. After scanning, the actual cost is reconciled " +
                "\u2014 if lower, the difference is refunded; if higher, additional credits are charged.");
            disclaimer.AddToClassList("lm-text-secondary");
            disclaimer.AddToClassList("lm-text-wrap");
            _stepReview.Add(disclaimer);

            var privacyBox = new HelpBox(
                "Your selected files will be uploaded to LoreMind and processed by an AI " +
                "to extract lore. Original files are deleted from storage after processing \u2014 " +
                "only the extracted lore is kept in your project.\n\n" +
                "Because your files are processed by AI, do not include files containing:\n" +
                "\u2022  API keys, passwords, or secrets\n" +
                "\u2022  Personal or sensitive information\n" +
                "\u2022  Proprietary source code you do not want processed by AI\n\n" +
                "By proceeding, you confirm the selected files are appropriate for AI processing.",
                HelpBoxMessageType.Warning);
            privacyBox.AddToClassList("lm-scanner-privacy-box");
            _stepReview.Add(privacyBox);

            _cantAffordBox = new HelpBox("", HelpBoxMessageType.Error);
            _cantAffordBox.AddToClassList("lm-mt-md");
            _cantAffordBox.AddToClassList("lm-hidden");
            _stepReview.Add(_cantAffordBox);

            _uploadErrorBox = new HelpBox("", HelpBoxMessageType.Error);
            _uploadErrorBox.AddToClassList("lm-mt-sm");
            _uploadErrorBox.AddToClassList("lm-hidden");
            _stepReview.Add(_uploadErrorBox);

            _contentArea.Add(_stepReview);
        }

        private void BuildStepTrack()
        {
            _stepTrack = new VisualElement();
            _stepTrack.AddToClassList("lm-scanner-progress");

            _progressBar = new ProgressBar();
            _progressBar.AddToClassList("lm-mb-sm");
            _stepTrack.Add(_progressBar);

            _progressDetail = new Label();
            _progressDetail.AddToClassList("lm-text-secondary");
            _progressDetail.AddToClassList("lm-text-wrap");
            _stepTrack.Add(_progressDetail);

            _jobCompleteBox = new HelpBox("", HelpBoxMessageType.Info);
            _jobCompleteBox.AddToClassList("lm-mt-md");
            _stepTrack.Add(_jobCompleteBox);

            _jobFailedBox = new HelpBox("", HelpBoxMessageType.Error);
            _jobFailedBox.AddToClassList("lm-mt-md");
            _stepTrack.Add(_jobFailedBox);

            _pollingLabel = new Label("Checking job status\u2026");
            _pollingLabel.AddToClassList("lm-text-secondary");
            _stepTrack.Add(_pollingLabel);

            _contentArea.Add(_stepTrack);
        }

        private void AddHowItWorksStep(VisualElement parent, string title, string description)
        {
            var step = new VisualElement();
            step.AddToClassList("lm-scanner-step");

            var titleLabel = new Label(title);
            titleLabel.AddToClassList("lm-scanner-step__title");
            step.Add(titleLabel);

            var descLabel = new Label(description);
            descLabel.AddToClassList("lm-scanner-step__desc");
            step.Add(descLabel);

            parent.Add(step);
        }

        #endregion

        #region Navigation

        private void NavigateToStep(ScannerStep step)
        {
            _currentStep = step;

            // Show only the active step container
            SetVisible(_stepConfigure, step == ScannerStep.Configure);
            SetVisible(_stepFiles, step == ScannerStep.Files);
            SetVisible(_stepReview, step == ScannerStep.Review);
            SetVisible(_stepTrack, step == ScannerStep.Track);

            UpdateStepBar();
            UpdateFooter();
            _contentScroll.scrollOffset = Vector2.zero;

            // Step-specific UI updates
            var settings = LoreMindProjectSettings.Instance;
            bool configured = settings != null && settings.IsEditorConfigured;
            _contentArea.SetEnabled(configured);

            switch (step)
            {
                case ScannerStep.Files:
                    SetVisible(_rescanNotice, _hasCompletedScan);
                    bool hasFiles = _hasDiscovered && _discoveredFiles.Count > 0;
                    SetVisible(_fileListContainer, hasFiles);
                    UpdateFileSummary();
                    break;
                case ScannerStep.Review:
                    UpdateReviewUI();
                    break;
                case ScannerStep.Track:
                    UpdateJobProgressUI();
                    break;
            }

            UpdateStatusIndicator();
        }

        private void UpdateStepBar()
        {
            int current = (int)_currentStep;
            for (int i = 0; i < _stepBarLabels.Length; i++)
            {
                var label = _stepBarLabels[i];
                label.RemoveFromClassList("lm-scanner-step-bar__item--active");
                label.RemoveFromClassList("lm-scanner-step-bar__item--completed");
                label.RemoveFromClassList("lm-scanner-step-bar__item--future");

                if (i == current)
                    label.AddToClassList("lm-scanner-step-bar__item--active");
                else if (i < current)
                    label.AddToClassList("lm-scanner-step-bar__item--completed");
                else
                    label.AddToClassList("lm-scanner-step-bar__item--future");
            }
        }

        private void UpdateFooter()
        {
            int selectedCount = GetSelectedFiles().Count;
            bool hasEstimate = _estimate != null && string.IsNullOrEmpty(_estimate.error);
            bool canAfford = hasEstimate && _estimate.availableCredits >= _estimate.estimatedCredits;

            switch (_currentStep)
            {
                case ScannerStep.Configure:
                    SetVisible(_backBtn, false);
                    _primaryBtn.text = "Discover Files";
                    _primaryBtn.SetEnabled(true);
                    SetVisible(_primaryBtn, true);
                    break;

                case ScannerStep.Files:
                    SetVisible(_backBtn, true);
                    _backBtn.text = "\u2190 Configure";
                    _primaryBtn.text = _isEstimating ? "Estimating\u2026" : "Estimate Cost";
                    _primaryBtn.SetEnabled(!_isEstimating && selectedCount > 0);
                    SetVisible(_primaryBtn, true);
                    break;

                case ScannerStep.Review:
                    SetVisible(_backBtn, true);
                    _backBtn.text = "\u2190 Files";
                    if (!canAfford && hasEstimate)
                    {
                        _primaryBtn.text = "Get More Credits";
                        _primaryBtn.SetEnabled(true);
                    }
                    else
                    {
                        _primaryBtn.text = _isUploading
                            ? "Uploading\u2026"
                            : $"Upload {selectedCount} Files (~{FormatCredits(_estimate?.estimatedCredits ?? 0)})";
                        _primaryBtn.SetEnabled(!_isUploading && canAfford && selectedCount > 0);
                    }
                    SetVisible(_primaryBtn, true);
                    break;

                case ScannerStep.Track:
                    string status = _jobStatus?.status;
                    bool isProcessing = status == null || status == "PROCESSING" || status == "QUEUED";

                    if (isProcessing)
                    {
                        SetVisible(_backBtn, false);
                        SetVisible(_primaryBtn, false);
                    }
                    else if (status == "COMPLETED")
                    {
                        SetVisible(_backBtn, true);
                        _backBtn.text = "Dismiss";
                        SetVisible(_primaryBtn, true);
                        _primaryBtn.text = "Review in Dashboard";
                        _primaryBtn.SetEnabled(true);
                    }
                    else // FAILED or unknown
                    {
                        SetVisible(_backBtn, true);
                        _backBtn.text = "Dismiss";
                        SetVisible(_primaryBtn, true);
                        _primaryBtn.text = "Try Again";
                        _primaryBtn.SetEnabled(true);
                    }
                    break;
            }
        }

        private void OnPrimaryClicked()
        {
            switch (_currentStep)
            {
                case ScannerStep.Configure:
                    RunDiscovery();
                    NavigateToStep(ScannerStep.Files);
                    break;
                case ScannerStep.Files:
                    RunEstimateAndAdvance();
                    break;
                case ScannerStep.Review:
                    bool hasEstimate = _estimate != null && string.IsNullOrEmpty(_estimate.error);
                    bool canAfford = hasEstimate && _estimate.availableCredits >= _estimate.estimatedCredits;
                    if (!canAfford && hasEstimate)
                        Application.OpenURL(GetSiteBaseUrl() + "/dashboard/billing");
                    else
                        RunUploadAndAdvance();
                    break;
                case ScannerStep.Track:
                    string status = _jobStatus?.status;
                    if (status == "COMPLETED")
                        OpenDashboard($"/lore/scanner/{_jobStatus.jobId}");
                    else if (status == "FAILED")
                        NavigateToStep(ScannerStep.Review);
                    break;
            }
        }

        private void OnBackClicked()
        {
            switch (_currentStep)
            {
                case ScannerStep.Files:
                    NavigateToStep(ScannerStep.Configure);
                    break;
                case ScannerStep.Review:
                    NavigateToStep(ScannerStep.Files);
                    break;
                case ScannerStep.Track:
                    DismissJob();
                    NavigateToStep(ScannerStep.Files);
                    break;
            }
        }

        private void OnStepBarClicked(int stepIndex)
        {
            // Only allow clicking completed (past) steps
            if (stepIndex < (int)_currentStep)
            {
                if (_currentStep == ScannerStep.Track)
                    DismissJob();
                NavigateToStep((ScannerStep)stepIndex);
            }
        }

        private static void SetVisible(VisualElement element, bool visible)
        {
            if (visible)
                element.RemoveFromClassList("lm-hidden");
            else
                element.AddToClassList("lm-hidden");
        }

        #endregion

        #region Step UI Updates

        private void UpdateFileSummary()
        {
            if (!_hasDiscovered)
            {
                _fileSummaryLabel.AddToClassList("lm-hidden");
                _noFilesBox.AddToClassList("lm-hidden");
                return;
            }

            int total = _discoveredFiles.Count;

            if (total == 0)
            {
                _fileSummaryLabel.AddToClassList("lm-hidden");
                _noFilesBox.RemoveFromClassList("lm-hidden");
                return;
            }

            _noFilesBox.AddToClassList("lm-hidden");

            int external = _discoveredFiles.Count(f => f.IsExternal);
            int selected = _discoveredFiles.Count(f => f.Selected);
            long selectedSize = _discoveredFiles.Where(f => f.Selected).Sum(f => f.SizeBytes);

            if (selected == 0)
                _noSelectionHint.RemoveFromClassList("lm-hidden");
            else
                _noSelectionHint.AddToClassList("lm-hidden");

            string summary = $"{total} files found";
            if (external > 0) summary += $" ({external} imported)";
            summary += $"  \u2022  {selected} selected ({FormatBytes(selectedSize)})";
            if (_skippedSensitiveCount > 0)
                summary += $"  \u2022  {_skippedSensitiveCount} skipped (names suggest keys or account settings)";

            _fileSummaryLabel.text = summary;
            _fileSummaryLabel.RemoveFromClassList("lm-hidden");
        }

        private void UpdateReviewUI()
        {
            int selectedCount = GetSelectedFiles().Count;
            long selectedSize = _discoveredFiles.Where(f => f.Selected).Sum(f => f.SizeBytes);
            _reviewSummaryLabel.text = $"{selectedCount} files selected ({FormatBytes(selectedSize)})";

            bool hasEstimate = _estimate != null && string.IsNullOrEmpty(_estimate.error);
            bool canAfford = hasEstimate && _estimate.availableCredits >= _estimate.estimatedCredits;

            if (hasEstimate)
            {
                _creditBar.SetValues(_estimate.estimatedCredits, _estimate.availableCredits,
                    _estimate.perFile?.Length ?? 0);
                _creditBar.RemoveFromClassList("lm-hidden");
            }
            else
            {
                _creditBar.AddToClassList("lm-hidden");
            }

            if (hasEstimate && !canAfford)
            {
                _cantAffordBox.text =
                    $"Not enough credits. This scan costs ~{FormatCredits(_estimate.estimatedCredits)} " +
                    $"but you only have {FormatCredits(_estimate.availableCredits)}.";
                _cantAffordBox.RemoveFromClassList("lm-hidden");
            }
            else
            {
                _cantAffordBox.AddToClassList("lm-hidden");
            }

            if (!string.IsNullOrEmpty(_uploadError))
            {
                _uploadErrorBox.text = _uploadError;
                _uploadErrorBox.RemoveFromClassList("lm-hidden");
            }
            else
            {
                _uploadErrorBox.AddToClassList("lm-hidden");
            }
        }

        private void UpdateJobProgressUI()
        {
            if (_jobStatus == null)
            {
                _progressBar.AddToClassList("lm-hidden");
                _progressDetail.AddToClassList("lm-hidden");
                _jobCompleteBox.AddToClassList("lm-hidden");
                _jobFailedBox.AddToClassList("lm-hidden");
                _pollingLabel.RemoveFromClassList("lm-hidden");
                return;
            }

            _pollingLabel.AddToClassList("lm-hidden");
            string status = _jobStatus.status ?? "UNKNOWN";

            if (status == "PROCESSING" || status == "QUEUED")
            {
                // Hide the progress bar — it's dishonest at 0% for the entire duration
                _progressBar.AddToClassList("lm-hidden");

                if (status == "QUEUED")
                {
                    _progressDetail.text =
                        $"Your scan of {_jobStatus.totalFiles} file{(_jobStatus.totalFiles != 1 ? "s" : "")} is queued. " +
                        "Processing will begin shortly.\n" +
                        "You can navigate away and come back anytime.";
                }
                else
                {
                    string elapsed = FormatElapsed(_jobStatus.startedAt);
                    _progressDetail.text =
                        $"Extracting lore from {_jobStatus.totalFiles} file{(_jobStatus.totalFiles != 1 ? "s" : "")}. " +
                        "This usually takes a few minutes." +
                        (elapsed != null ? $"\nElapsed: {elapsed}" : "") +
                        "\nYou can navigate away and come back anytime.";
                }
                _progressDetail.RemoveFromClassList("lm-hidden");

                _jobCompleteBox.AddToClassList("lm-hidden");
                _jobFailedBox.AddToClassList("lm-hidden");
            }
            else if (status == "COMPLETED")
            {
                _progressBar.value = 100f;
                _progressBar.title = "Complete";
                _progressBar.RemoveFromClassList("lm-hidden");

                _progressDetail.AddToClassList("lm-hidden");

                int extractionCount = _jobStatus.extractions?.Length ?? 0;
                string costSummary = "";
                if (_jobStatus.actualCredits > 0)
                {
                    costSummary = $"\nCredits used: {FormatCredits(_jobStatus.actualCredits)}";
                    if (_jobStatus.estimatedCredits > 0 && Mathf.Abs(_jobStatus.actualCredits - _jobStatus.estimatedCredits) > 0.5f)
                    {
                        float diff = _jobStatus.estimatedCredits - _jobStatus.actualCredits;
                        costSummary += diff > 0
                            ? $" ({FormatCredits(diff)} refunded)"
                            : $" ({FormatCredits(-diff)} additional charged)";
                    }
                }
                _jobCompleteBox.text =
                    $"Scan complete \u2014 {extractionCount} lore entries extracted " +
                    $"from {_jobStatus.totalFiles} files.{costSummary}\n\n" +
                    "Review and approve extractions on the web dashboard. " +
                    "Approved entries become part of your lore library immediately.";
                _jobCompleteBox.RemoveFromClassList("lm-hidden");
                _jobFailedBox.AddToClassList("lm-hidden");
            }
            else if (status == "FAILED")
            {
                _progressBar.AddToClassList("lm-hidden");
                _progressDetail.AddToClassList("lm-hidden");
                _jobCompleteBox.AddToClassList("lm-hidden");

                _jobFailedBox.text = !string.IsNullOrEmpty(_jobStatus.error)
                    ? _jobStatus.error
                    : "The scan encountered an error. Try uploading again.";
                _jobFailedBox.RemoveFromClassList("lm-hidden");
            }

            UpdateFooter();
        }

        private void UpdateRescanUI()
        {
            _rescanBtn.SetEnabled(!_isRescanning);
            _rescanBtn.text = _isRescanning ? "Checking\u2026" : "Check for Changes";

            if (_rescanResult == null)
            {
                _rescanResultContainer.AddToClassList("lm-hidden");
                return;
            }

            _rescanResultContainer.RemoveFromClassList("lm-hidden");

            if (!string.IsNullOrEmpty(_rescanResult.error))
            {
                _rescanResultBox.messageType = HelpBoxMessageType.Error;
                _rescanResultBox.text = _rescanResult.error;
                return;
            }

            int changedCount = _rescanResult.changed?.Length ?? 0;
            int addedCount = _rescanResult.added?.Length ?? 0;
            int deletedCount = _rescanResult.deleted?.Length ?? 0;
            bool hasChanges = changedCount > 0 || addedCount > 0 || deletedCount > 0;

            if (hasChanges)
            {
                _rescanResultBox.messageType = HelpBoxMessageType.Warning;
                _rescanResultBox.text =
                    $"{changedCount} changed  \u2022  " +
                    $"{addedCount} added  \u2022  " +
                    $"{deletedCount} removed\n\n" +
                    "Upload changed files to update your lore library.";
            }
            else
            {
                _rescanResultBox.messageType = HelpBoxMessageType.Info;
                _rescanResultBox.text = "No changes detected. Your lore library is in sync.";
            }
        }

        #endregion

        #region File List

        private void RebuildFileList()
        {
            _fileListScroll.Clear();
            RebuildCategoryToolbar();

            string currentDir = null;
            for (int i = 0; i < _discoveredFiles.Count; i++)
            {
                var file = _discoveredFiles[i];

                string dir = file.IsExternal
                    ? "[Imported]"
                    : (System.IO.Path.GetDirectoryName(file.RelativePath)?.Replace('\\', '/') ?? "");

                if (dir != currentDir)
                {
                    currentDir = dir;
                    string displayDir = string.IsNullOrEmpty(dir) ? "Assets/" : dir;

                    var dirRow = new VisualElement();
                    dirRow.AddToClassList("lm-scanner-dir-header");

                    var dirLabel = new Label(displayDir);
                    dirLabel.AddToClassList("lm-scanner-dir-header__label");
                    dirRow.Add(dirLabel);

                    // Add exclude button for non-imported directories
                    if (dir != "[Imported]" && !string.IsNullOrEmpty(dir))
                    {
                        string capturedDir = dir;
                        var excludeBtn = new Button(() => ExcludeDirectory(capturedDir)) { text = "Exclude" };
                        excludeBtn.AddToClassList("lm-scanner-dir-header__exclude");
                        dirRow.Add(excludeBtn);
                    }

                    _fileListScroll.Add(dirRow);
                }

                AddFileRow(file, i);
            }
        }

        private void RebuildCategoryToolbar()
        {
            _categoryToolbar.Clear();

            var groups = _discoveredFiles
                .GroupBy(f => f.Category)
                .OrderBy(g => g.Key)
                .ToList();

            foreach (var group in groups)
            {
                string category = group.Key;
                int total = group.Count();
                int selected = group.Count(f => f.Selected);

                var btn = new Button(() => ToggleCategory(category))
                {
                    text = $"{selected}/{total} {category}"
                };
                btn.AddToClassList("lm-scanner-category-btn");

                if (selected == total)
                    btn.AddToClassList("lm-scanner-category-btn--all");
                else if (selected > 0)
                    btn.AddToClassList("lm-scanner-category-btn--partial");
                else
                    btn.AddToClassList("lm-scanner-category-btn--none");

                btn.tooltip = selected == total
                    ? $"Deselect all {category} files"
                    : $"Select all {category} files";

                _categoryToolbar.Add(btn);
            }
        }

        private void ToggleCategory(string category)
        {
            var files = _discoveredFiles.Where(f => f.Category == category).ToList();
            bool allSelected = files.All(f => f.Selected);
            bool newValue = !allSelected;

            foreach (var f in files)
                f.Selected = newValue;

            _estimate = null;
            RebuildFileList();
            UpdateFileSummary();
            UpdateFooter();
        }

        private void ExcludeDirectory(string dir)
        {
            // Add to custom exclusions
            string current = _customExclusionPaths.TrimEnd();
            if (!string.IsNullOrEmpty(current))
                _customExclusionPaths = current + "\n" + dir;
            else
                _customExclusionPaths = dir;

            LoreMindEditorPrefs.SetString(PREF_CUSTOM_EXCLUSIONS, _customExclusionPaths);
            _customExclusionsField.SetValueWithoutNotify(_customExclusionPaths);

            // Re-discover to apply the new exclusion
            RunDiscovery();
        }

        private void AddFileRow(DiscoveredFile file, int index)
        {
            var row = new VisualElement();
            row.AddToClassList("lm-scanner-file-row");

            var toggle = new Toggle { value = file.Selected };
            toggle.AddToClassList("lm-scanner-file-row__toggle");
            toggle.RegisterValueChangedCallback(evt =>
            {
                file.Selected = evt.newValue;
                _estimate = null;
                UpdateFileSummary();
                UpdateFooter();
            });
            row.Add(toggle);

            var nameLabel = new Label(file.Filename);
            nameLabel.AddToClassList("lm-scanner-file-row__name");
            row.Add(nameLabel);

            var meta = new VisualElement();
            meta.AddToClassList("lm-scanner-file-row__meta");

            var catLabel = new Label(file.Category);
            catLabel.AddToClassList("lm-scanner-file-row__category");
            meta.Add(catLabel);

            var sizeLabel = new Label(FormatBytes(file.SizeBytes));
            sizeLabel.AddToClassList("lm-scanner-file-row__size");
            meta.Add(sizeLabel);

            if (file.IsExternal)
            {
                int capturedIndex = index;
                var removeBtn = new Button(() => RemoveFile(capturedIndex)) { text = "\u00d7" };
                removeBtn.AddToClassList("lm-scanner-file-row__remove");
                meta.Add(removeBtn);
            }

            row.Add(meta);
            _fileListScroll.Add(row);
        }

        private void RemoveFile(int index)
        {
            if (index >= 0 && index < _discoveredFiles.Count)
            {
                _discoveredFiles.RemoveAt(index);
                _estimate = null;
                RebuildFileList();
                UpdateFileSummary();
                bool hasFiles = _discoveredFiles.Count > 0;
                SetVisible(_fileListContainer, hasFiles);
                UpdateFooter();
            }
        }

        private void SetAllSelected(bool selected)
        {
            foreach (var f in _discoveredFiles) f.Selected = selected;
            _estimate = null;
            RebuildFileList();
            UpdateFileSummary();
            UpdateFooter();
        }

        #endregion

        #region Async Operations

        private async void RunEstimateAndAdvance()
        {
            _isEstimating = true;
            _estimate = null;
            _estimateError.AddToClassList("lm-hidden");
            UpdateFooter();

            try
            {
                var client = CreateApiClient();
                if (client == null)
                {
                    _estimate = new ScanEstimateResponse { error = "Editor API key not configured." };
                    return;
                }

                var selected = GetSelectedFiles();
                var fileInfos = selected.Select(f => new ScanEstimateFileInfo
                {
                    filename = f.Filename,
                    sizeBytes = f.SizeBytes
                }).ToArray();

                _estimate = await client.EstimateAsync(fileInfos);
            }
            catch (Exception ex)
            {
                LoreMindLogger.LogError(LogCategory.Editor, $"[Scanner] Estimate failed: {ex.Message}");
                _estimate = new ScanEstimateResponse { error = ex.Message };
            }
            finally
            {
                _isEstimating = false;

                bool hasError = _estimate != null && !string.IsNullOrEmpty(_estimate.error);
                if (hasError)
                {
                    _estimateError.text = _estimate.error;
                    _estimateError.RemoveFromClassList("lm-hidden");
                    UpdateFooter();
                }
                else
                {
                    NavigateToStep(ScannerStep.Review);
                }
            }
        }

        private async void RunUploadAndAdvance()
        {
            _isUploading = true;
            _uploadError = null;
            UpdateReviewUI();
            UpdateFooter();

            string tempZipPath = null;

            try
            {
                var client = CreateApiClient();
                if (client == null)
                {
                    _uploadError = "Editor API key not configured.";
                    return;
                }

                var selected = GetSelectedFiles();
                string idempotencyKey = Guid.NewGuid().ToString();
                string userContext = BuildUserContext();

                // Quick check for keys in the files about to leave this machine
                // (read off the main thread so the Editor stays responsive)
                var findings = await Task.Run(() => FileDiscovery.FindLikelySecrets(selected));
                if (findings.Count > 0 && !ConfirmUploadDespiteSecrets(findings))
                {
                    _uploadError = "Upload cancelled: some selected files look like they contain keys or passwords. " +
                                   "Deselect them and try again.";
                    return;
                }

                // Compute content hashes (needed for manifest validation), off the main thread
                await Task.Run(() => FileDiscovery.ComputeAllHashes(selected));

                // Step 1: Submit archive manifest
                var manifestFiles = BuildArchiveManifest(selected);
                long totalSizeBytes = selected.Sum(f => f.SizeBytes);

                LoreMindLogger.LogDebug(LogCategory.Editor,
                    $"[Scanner] Submitting archive manifest ({manifestFiles.Length} files, {totalSizeBytes} bytes)");

                var submitResponse = await client.SubmitArchiveAsync(
                    manifestFiles, userContext, idempotencyKey, totalSizeBytes);

                if (!string.IsNullOrEmpty(submitResponse?.error))
                {
                    _uploadError = submitResponse.error;
                    return;
                }

                if (string.IsNullOrEmpty(submitResponse?.jobId) || string.IsNullOrEmpty(submitResponse?.uploadUrl))
                {
                    _uploadError = "Unexpected response from server. Please try again.";
                    return;
                }

                string jobId = submitResponse.jobId;
                string uploadUrl = submitResponse.uploadUrl;

                LoreMindLogger.LogDebug(LogCategory.Editor,
                    $"[Scanner] Manifest accepted, job ID: {jobId}. Creating archive...");

                // Step 2: Create ZIP (off the main thread) and upload to signed URL
                tempZipPath = await Task.Run(() => CreateTempZipArchive(selected));

                LoreMindLogger.LogDebug(LogCategory.Editor,
                    $"[Scanner] Archive created at {tempZipPath}. Uploading...");

                // The progress callback runs on the main thread (the upload loop awaits
                // Task.Yield there), so the button can be updated directly, and only
                // when the shown percentage changes
                int shownPercent = -1;
                await client.UploadArchiveAsync(uploadUrl, tempZipPath, progress =>
                {
                    int pct = Mathf.RoundToInt(progress * 100f);
                    if (_isUploading && pct != shownPercent && _primaryBtn != null)
                    {
                        shownPercent = pct;
                        _primaryBtn.text = $"Uploading\u2026 {pct}%";
                    }
                });

                LoreMindLogger.LogDebug(LogCategory.Editor,
                    $"[Scanner] Archive uploaded. Confirming...");

                // Step 3: Confirm upload
                var confirmResponse = await client.ConfirmArchiveAsync(jobId);

                if (!string.IsNullOrEmpty(confirmResponse?.error))
                {
                    _uploadError = confirmResponse.error;
                    return;
                }

                _activeJobId = jobId;
                _jobStatus = null;
                LoreMindEditorPrefs.SetString(PREF_ACTIVE_JOB_ID, _activeJobId);
                LoreMindLogger.LogDebug(LogCategory.Editor,
                    $"[Scanner] Upload confirmed, job ID: {_activeJobId}");
            }
            catch (Exception ex)
            {
                LoreMindLogger.LogError(LogCategory.Editor, $"[Scanner] Upload failed: {ex.Message}");
                _uploadError = ex.Message;
            }
            finally
            {
                // Clean up temp ZIP
                if (tempZipPath != null && File.Exists(tempZipPath))
                {
                    try { File.Delete(tempZipPath); }
                    catch { /* best effort */ }
                }

                _isUploading = false;

                if (_activeJobId != null && string.IsNullOrEmpty(_uploadError))
                {
                    NavigateToStep(ScannerStep.Track);
                }
                else
                {
                    UpdateReviewUI();
                    UpdateFooter();
                }
            }
        }

        private ArchiveManifestFile[] BuildArchiveManifest(List<DiscoveredFile> files)
        {
            var manifest = new ArchiveManifestFile[files.Count];
            for (int i = 0; i < files.Count; i++)
            {
                manifest[i] = new ArchiveManifestFile
                {
                    filename = files[i].Filename,
                    relativePath = files[i].RelativePath,
                    sizeBytes = files[i].SizeBytes,
                    contentHash = files[i].ContentHash
                };
            }
            return manifest;
        }

        /// <summary>
        /// Asks before uploading files that look like they contain secrets.
        /// </summary>
        /// <returns>True to upload anyway</returns>
        private static bool ConfirmUploadDespiteSecrets(List<FileDiscovery.SecretFinding> findings)
        {
            const int maxListed = 10;
            var lines = findings.Take(maxListed).Select(f => $"\u2022 {f.File.RelativePath} ({f.Kind})");
            string list = string.Join("\n", lines);
            if (findings.Count > maxListed)
                list += $"\n\u2022 ...and {findings.Count - maxListed} more";

            return EditorUtility.DisplayDialog(
                "Possible secrets in selected files",
                "These files look like they contain keys, passwords or account settings:\n\n" + list +
                "\n\nUploaded files are sent to LoreMind for lore extraction. Upload them anyway?",
                "Upload Anyway",
                "Cancel");
        }

        private static string CreateTempZipArchive(List<DiscoveredFile> files)
        {
            string tempZip = Path.Combine(Path.GetTempPath(), $"loremind-scan-{Guid.NewGuid():N}.zip");

            using (var zip = ZipFile.Open(tempZip, ZipArchiveMode.Create))
            {
                foreach (var file in files)
                {
                    zip.CreateEntryFromFile(file.FullPath, file.RelativePath, System.IO.Compression.CompressionLevel.Optimal);
                }
            }

            return tempZip;
        }

        private void PollJobStatus()
        {
            if (_activeJobId == null || _isPolling) return;

            bool isActive = _jobStatus == null ||
                            _jobStatus.status == "QUEUED" ||
                            _jobStatus.status == "PROCESSING";

            if (isActive)
                PollJobStatusAsync();
        }

        private async void PollJobStatusAsync()
        {
            if (_isPolling || string.IsNullOrEmpty(_activeJobId)) return;

            _isPolling = true;

            try
            {
                var client = CreateApiClient();
                if (client == null) return;

                var response = await client.GetJobStatusAsync(_activeJobId);

                if (response != null && !string.IsNullOrEmpty(response.status))
                {
                    _jobStatus = response;

                    if (_jobStatus.status == "COMPLETED" && !_hasCompletedScan)
                    {
                        _hasCompletedScan = true;
                        LoreMindEditorPrefs.SetBool(PREF_HAS_COMPLETED_SCAN, true);
                    }
                }
            }
            catch (Exception ex)
            {
                LoreMindLogger.LogError(LogCategory.Editor, $"[Scanner] Poll failed: {ex.Message}");
            }
            finally
            {
                _isPolling = false;
                if (_currentStep == ScannerStep.Track)
                {
                    UpdateJobProgressUI();
                    UpdateStatusIndicator();
                }
            }
        }

        private async void RunRescan()
        {
            _isRescanning = true;
            _rescanResult = null;
            UpdateRescanUI();

            try
            {
                var client = CreateApiClient();
                if (client == null) return;

                // Only the files the user selected leave this machine (as name + hash)
                var selected = GetSelectedFiles();
                if (selected.Count == 0)
                {
                    _rescanResult = new ScanRescanResponse { error = "Select the files to check for changes." };
                    return;
                }

                await Task.Run(() => FileDiscovery.ComputeAllHashes(selected));

                var fileHashes = selected.Select(f => new ScanRescanFileHash
                {
                    filename = f.Filename,
                    contentHash = f.ContentHash
                }).ToArray();

                _rescanResult = await client.RescanAsync(fileHashes);
            }
            catch (Exception ex)
            {
                LoreMindLogger.LogError(LogCategory.Editor, $"[Scanner] Rescan failed: {ex.Message}");
                _rescanResult = new ScanRescanResponse { error = ex.Message };
            }
            finally
            {
                _isRescanning = false;
                UpdateRescanUI();
            }
        }

        private void DismissRescanResult()
        {
            _rescanResult = null;
            UpdateRescanUI();
        }

        private void DismissJob()
        {
            if (_jobStatus != null && _jobStatus.status == "COMPLETED")
            {
                _hasCompletedScan = true;
                LoreMindEditorPrefs.SetBool(PREF_HAS_COMPLETED_SCAN, true);
            }
            _activeJobId = null;
            _jobStatus = null;
            LoreMindEditorPrefs.SetString(PREF_ACTIVE_JOB_ID, "");
            UpdateStatusIndicator();
        }

        #endregion

        #region Discovery Actions

        private void RunDiscovery()
        {
            string searchRoot = Application.dataPath;
            string[] excludedPaths = BuildExclusionPaths();

            var externals = _discoveredFiles.Where(f => f.IsExternal).ToList();

            _discoveredFiles = FileDiscovery.DiscoverFiles(searchRoot, excludedPaths, _includeCSFiles, out _skippedSensitiveCount);
            _discoveredFiles.AddRange(externals);
            _hasDiscovered = true;
            _estimate = null;
            _rescanResult = null;

            RebuildFileList();

            bool hasFiles = _discoveredFiles.Count > 0;
            SetVisible(_fileListContainer, hasFiles);
            UpdateFileSummary();
            UpdateFooter();
        }

        private void AddExternalFiles()
        {
            string path = EditorUtility.OpenFilePanelWithFilters(
                "Import Lore Files",
                "",
                new[]
                {
                    "All Supported", "txt,md,markdown,html,ink,yarn,tw,twee,rpy,json,csv,tsv,xml,yaml,yml,toml,asset,playable,prefab,unity,cs,gd,tres,tscn,dtl,po,strings,resx,xliff",
                    "Text & Docs", "txt,md,markdown,html",
                    "Dialogue Scripts", "ink,yarn,tw,twee,rpy,dtl",
                    "Data Files", "json,csv,tsv,xml,yaml,yml,toml",
                    "Unity Assets", "asset,playable,prefab,unity",
                    "Godot Resources", "tres,tscn,gd",
                    "Localization", "po,strings,resx,xliff",
                    "All Files", "*"
                });

            if (string.IsNullOrEmpty(path)) return;
            if (_discoveredFiles.Any(f => f.FullPath == path)) return;

            if (FileDiscovery.IsSensitiveFile(Path.GetFileName(path)) &&
                !EditorUtility.DisplayDialog(
                    "File may contain secrets",
                    $"'{Path.GetFileName(path)}' is usually a configuration file with keys or account settings, not lore. Add it anyway?",
                    "Add Anyway",
                    "Cancel"))
            {
                return;
            }

            var file = FileDiscovery.CreateExternalFile(path);
            if (file != null)
            {
                _discoveredFiles.Add(file);
                if (!_hasDiscovered) _hasDiscovered = true;
                RebuildFileList();
                bool hasFiles = _discoveredFiles.Count > 0;
                SetVisible(_fileListContainer, hasFiles);
                UpdateFileSummary();
                UpdateFooter();
            }
        }

        #endregion

        #region Helpers

        private ScannerApiClient CreateApiClient()
        {
            return LoreMindEditorClients.CreateScannerApiClient(LoreMindProjectSettings.Instance);
        }

        private List<DiscoveredFile> GetSelectedFiles()
        {
            return _discoveredFiles.Where(f => f.Selected).ToList();
        }

        private string BuildUserContext()
        {
            var parts = new List<string>();

            string projectName = Application.productName;
            if (!string.IsNullOrEmpty(projectName))
                parts.Add($"Project: {projectName}");

            if (!string.IsNullOrWhiteSpace(_genre))
                parts.Add($"Genre: {_genre.Trim()}");

            if (!string.IsNullOrWhiteSpace(_settingDescription))
                parts.Add($"Setting: {_settingDescription.Trim()}");

            return parts.Count > 0 ? string.Join("\n", parts) : null;
        }

        private string[] BuildExclusionPaths()
        {
            var paths = new List<string>();

            for (int i = 0; i < FileDiscovery.DefaultExcludedPaths.Length; i++)
            {
                if (_defaultExclusionToggles[i])
                    paths.Add(FileDiscovery.DefaultExcludedPaths[i]);
            }

            if (!string.IsNullOrEmpty(_customExclusionPaths))
            {
                string[] custom = _customExclusionPaths.Split(
                    new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var line in custom)
                {
                    string trimmed = line.Trim();
                    if (!string.IsNullOrEmpty(trimmed))
                        paths.Add(trimmed);
                }
            }

            return paths.ToArray();
        }

        private void OpenDashboard(string path = "")
        {
            Application.OpenURL(GetDashboardUrl() + path);
        }

        private string GetDashboardUrl()
        {
            return GetSiteBaseUrl() + "/dashboard";
        }

        private void LoadPrefs()
        {
            _genre = LoreMindEditorPrefs.GetString(PREF_GENRE, "");
            _settingDescription = LoreMindEditorPrefs.GetString(PREF_SETTING_DESC, "");
            // One-time migration: reset Include CS to off for privacy-by-default
            if (!LoreMindEditorPrefs.GetBool(PREF_PRIVACY_MIGRATION, false))
            {
                LoreMindEditorPrefs.SetBool(PREF_INCLUDE_CS, false);
                LoreMindEditorPrefs.SetBool(PREF_PRIVACY_MIGRATION, true);
            }
            _includeCSFiles = LoreMindEditorPrefs.GetBool(PREF_INCLUDE_CS, false);
            _customExclusionPaths = LoreMindEditorPrefs.GetString(PREF_CUSTOM_EXCLUSIONS, "");
            _hasCompletedScan = LoreMindEditorPrefs.GetBool(PREF_HAS_COMPLETED_SCAN, false);

            _activeJobId = LoreMindEditorPrefs.GetString(PREF_ACTIVE_JOB_ID, "");
            if (string.IsNullOrEmpty(_activeJobId))
                _activeJobId = null;

            _defaultExclusionToggles = new bool[FileDiscovery.DefaultExcludedPaths.Length];
            for (int i = 0; i < _defaultExclusionToggles.Length; i++)
                _defaultExclusionToggles[i] = true;

            string saved = LoreMindEditorPrefs.GetString(PREF_EXCLUSION_TOGGLES, "");
            if (!string.IsNullOrEmpty(saved))
            {
                string[] parts = saved.Split(',');
                for (int i = 0; i < parts.Length && i < _defaultExclusionToggles.Length; i++)
                {
                    if (bool.TryParse(parts[i], out bool val))
                        _defaultExclusionToggles[i] = val;
                }
            }
        }

        private void SaveExclusionToggles()
        {
            var parts = new string[_defaultExclusionToggles.Length];
            for (int i = 0; i < _defaultExclusionToggles.Length; i++)
                parts[i] = _defaultExclusionToggles[i].ToString();
            LoreMindEditorPrefs.SetString(PREF_EXCLUSION_TOGGLES, string.Join(",", parts));
        }

        private static string FormatCredits(float credits)
        {
            if (credits < 0.1f) return "< 1 credits";
            return credits.ToString("N0") + " credits";
        }

        private static string FormatElapsed(string isoTimestamp)
        {
            if (string.IsNullOrEmpty(isoTimestamp)) return null;
            if (!System.DateTime.TryParse(isoTimestamp, null,
                    System.Globalization.DateTimeStyles.RoundtripKind, out var started))
                return null;
            var elapsed = System.DateTime.UtcNow - started.ToUniversalTime();
            int totalSeconds = (int)elapsed.TotalSeconds;
            if (totalSeconds < 0) totalSeconds = 0;
            if (totalSeconds < 60) return $"{totalSeconds}s";
            int mins = totalSeconds / 60;
            int secs = totalSeconds % 60;
            return secs > 0 ? $"{mins}m {secs}s" : $"{mins}m";
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes < 1024) return $"{bytes} B";
            if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
            return $"{bytes / (1024.0 * 1024.0):F1} MB";
        }

        #endregion
    }
}
#endif
