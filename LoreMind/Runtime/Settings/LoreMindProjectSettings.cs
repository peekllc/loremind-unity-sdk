using UnityEngine;
using System;
using Peek.LoreMind.Core;
using Peek.LoreMind.Cloud;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Peek.LoreMind
{
    /// <summary>
    /// Speech-To-Text provider types for optional voice input.
    /// </summary>
    public enum STTProviderType
    {
        None,
        Whisper
    }

    /// <summary>
    /// Centralized project settings for LoreMind.
    /// Configure your API keys and settings here.
    /// </summary>
    [CreateAssetMenu(fileName = "LoreMindProjectSettings", menuName = "LoreMind/Project Settings")]
    public class LoreMindProjectSettings : ScriptableObject
    {
        private static LoreMindProjectSettings _instance;

        private void OnEnable()
        {
            if (_instance == null)
                _instance = this;
            LoreMindLogger.RefreshLogLevel();
        }

        private void OnValidate()
        {
            // Inspector edits (including the log level) take effect immediately
            LoreMindLogger.RefreshLogLevel();
        }

        private void OnDisable()
        {
            if (_instance == this)
                _instance = null;
        }

        /// <summary>
        /// Singleton instance. Automatically loads existing settings or creates new asset if missing.
        /// </summary>
        public static LoreMindProjectSettings Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = LoadOrCreateSettings();
                }
                return _instance;
            }
        }

        #region Project Configuration (Required)

        [Header("Project Configuration")]
        [Tooltip("API Base URL. Leave empty for production (https://loremind.peekgames.dev/api/loremind/v1). " +
                 "Must be https; your API keys are sent to this address.")]
        public string cloudBaseUrl = "";

        #endregion

        #region Server Mediated Mode (Editor Testing)

#if UNITY_EDITOR
        // These are stored in per-project EditorUserSettings, NOT in the ScriptableObject,
        // to ensure they are NEVER included in builds.

        private const string PREF_EDITOR_API_KEY = "LoreMind_EditorApiKey";
        private const string PREF_SERVER_API_KEY = "LoreMind_ServerApiKey";
        private const string PREF_TEST_PLAYER_ID = "LoreMind_TestPlayerId";
        private const string PREF_SELECTED_TEST_PLAYER_DB_ID = "LoreMind_SelectedTestPlayerDbId";
        private const string PREF_USE_CUSTOM_PLAYER_ID = "LoreMind_UseCustomPlayerId";
        private const string PREF_CUSTOM_PLAYER_ID = "LoreMind_CustomPlayerId";

        /// <summary>
        /// Editor API key (sk_editor_*) for Unity Editor tools (fetching Entity Minds, etc.).
        /// Stored in per-project EditorUserSettings - NEVER included in builds.
        /// </summary>
        public string EditorApiKey
        {
            get => LoreMindEditorPrefs.GetString(PREF_EDITOR_API_KEY, "");
            // Pasted keys often carry a trailing newline, which would break the HTTP header
            set => LoreMindEditorPrefs.SetString(PREF_EDITOR_API_KEY, value?.Trim() ?? "");
        }

        /// <summary>
        /// Returns true if the Editor API key has a valid format (sk_editor_*).
        /// Does not validate against the server.
        /// </summary>
        public bool HasValidEditorApiKey =>
            !string.IsNullOrEmpty(EditorApiKey) &&
            EditorApiKey.StartsWith("sk_editor_");

        /// <summary>
        /// Returns true if Editor tools can function.
        /// Requires Editor API key (project is identified by the key).
        /// </summary>
        public bool IsEditorConfigured => HasValidEditorApiKey;

        /// <summary>
        /// Server API key (sk_server_*) for testing Server Mediated mode in Editor.
        /// Stored in per-project EditorUserSettings - NEVER included in builds.
        /// </summary>
        public string ServerApiKey
        {
            get => LoreMindEditorPrefs.GetString(PREF_SERVER_API_KEY, "");
            set => LoreMindEditorPrefs.SetString(PREF_SERVER_API_KEY, value?.Trim() ?? "");
        }

        /// <summary>
        /// Database ID of the selected test player (from the dropdown).
        /// Empty string means "Custom ID" mode or no test player selected.
        /// Stored in per-project EditorUserSettings - NEVER included in builds.
        /// </summary>
        public string SelectedTestPlayerDbId
        {
            get => LoreMindEditorPrefs.GetString(PREF_SELECTED_TEST_PLAYER_DB_ID, "");
            set => LoreMindEditorPrefs.SetString(PREF_SELECTED_TEST_PLAYER_DB_ID, value);
        }

        /// <summary>
        /// Whether to use a custom player ID instead of a selected test player.
        /// Stored in per-project EditorUserSettings - NEVER included in builds.
        /// </summary>
        public bool UseCustomPlayerId
        {
            get => LoreMindEditorPrefs.GetBool(PREF_USE_CUSTOM_PLAYER_ID, true);
            set => LoreMindEditorPrefs.SetBool(PREF_USE_CUSTOM_PLAYER_ID, value);
        }

        /// <summary>
        /// Custom player ID when UseCustomPlayerId is true.
        /// Stored in per-project EditorUserSettings - NEVER included in builds.
        /// </summary>
        public string CustomPlayerId
        {
            get => LoreMindEditorPrefs.GetString(PREF_CUSTOM_PLAYER_ID, "test_player_1");
            set => LoreMindEditorPrefs.SetString(PREF_CUSTOM_PLAYER_ID, value);
        }

        /// <summary>
        /// Test player ID for testing Server Mediated mode in Editor.
        /// Returns the appropriate playerId based on selection mode.
        /// Stored in per-project EditorUserSettings - NEVER included in builds.
        /// </summary>
        public string TestPlayerId
        {
            get
            {
                if (UseCustomPlayerId || string.IsNullOrEmpty(SelectedTestPlayerDbId))
                {
                    return CustomPlayerId;
                }
                // When a test player is selected, return the cached playerId
                return LoreMindEditorPrefs.GetString(PREF_TEST_PLAYER_ID, "test_player_1");
            }
            set => LoreMindEditorPrefs.SetString(PREF_TEST_PLAYER_ID, value);
        }

        /// <summary>
        /// Clears all test player selection state and resets to defaults.
        /// </summary>
        public void ClearTestPlayerSelection()
        {
            SelectedTestPlayerDbId = "";
            UseCustomPlayerId = true;
            CustomPlayerId = "test_player_1";
            LoreMindEditorPrefs.SetString(PREF_TEST_PLAYER_ID, "test_player_1");
        }

        /// <summary>
        /// Returns true if the Server API key has a valid format (sk_server_*).
        /// </summary>
        public bool HasValidServerApiKey =>
            !string.IsNullOrEmpty(ServerApiKey) &&
            ServerApiKey.StartsWith("sk_server_");

        /// <summary>
        /// Returns true if Server Mediated mode is configured for Editor testing.
        /// </summary>
        public bool IsServerMediatedConfigured =>
            HasValidServerApiKey &&
            !string.IsNullOrEmpty(TestPlayerId);

#endif

        #endregion

        #region Voice Input (Optional)

        [Header("Voice Input (Optional)")]
        [Tooltip("Enable speech-to-text for voice input. Requires whisper.unity package.")]
        public bool enableSTT = false;

        [Tooltip("STT provider (requires whisper.unity package installed via UPM)")]
        public STTProviderType sttProvider = STTProviderType.None;

        // Stored under a new name on purpose. SDK 1.0.8 and earlier saved
        // "whisperLanguage: en" but never applied it; reading that old value would
        // silently switch upgraded projects whose WhisperManager uses another language.
        [Tooltip("Language code for Whisper transcription (e.g. 'en', 'de'; 'auto' detects it). Applied to the scene's WhisperManager at startup. Empty (the default) keeps the WhisperManager's own setting.")]
        [SerializeField] private string whisperLanguageOverride = "";

        /// <summary>
        /// Whisper transcription language applied to the scene's WhisperManager (for
        /// example "en", "de"; "auto" detects it). Empty (the default) keeps the
        /// WhisperManager component's own language.
        /// </summary>
        public string whisperLanguage
        {
            get => whisperLanguageOverride ?? "";
            set => whisperLanguageOverride = value?.Trim() ?? "";
        }

        [Header("Microphone Settings")]
        [Tooltip("Preferred microphone device (empty = system default)")]
        public string defaultMicrophoneDevice = "";

        [Tooltip("Audio provider type")]
        public AudioProviderType defaultAudioProvider = AudioProviderType.UnityMicrophone;

        [Tooltip("Sample rate in Hz")]
        public int defaultSampleRate = 16000;

        [Tooltip("Maximum recording duration in seconds")]
        public int defaultMaxRecordingSeconds = 30;

        #endregion


        #region Debug & Logging

        [Header("Debug & Logging")]
        [Tooltip("Log level for LoreMind messages. Errors (the default) shows failures such as a missing key or an unreachable backend.")]
        public LogLevel defaultLogLevel = LogLevel.Errors;

        [Tooltip("Show debug gizmos in scene view")]
        public bool showGizmosByDefault = false;

        [Tooltip("Enable audio monitoring (hear microphone through speakers)")]
        public bool enableMonitoringByDefault = false;

        [Tooltip("Show debug GUI overlay at runtime")]
        public bool showDebugGUIByDefault = false;

        #endregion

        #region Transport Configuration

        [Header("Transport Configuration")]
        [Tooltip("How NPC requests are routed to the LoreMind API.\n\n" +
                 "EditorDirect: Direct API calls using Server Key (Editor testing only; a client build with this mode fails)\n\n" +
                 "CustomBackend: Route through your backend URL (works in builds)\n\n" +
                 "SetInCode: Your code passes its own transport to LoreMindNPC.SetTransport() (works in builds)")]
        public TransportMode transportMode = TransportMode.EditorDirect;

        [Tooltip("Your backend URL when using CustomBackend mode (e.g., https://myserver.com/api/loremind).\n\n" +
                 "Your backend should forward requests to LoreMind API with your Server Key.")]
        public string customBackendUrl = "";

        /// <summary>
        /// Returns true if the custom backend URL is configured.
        /// </summary>
        public bool HasCustomBackendUrl => !string.IsNullOrEmpty(customBackendUrl);

        /// <summary>
        /// Returns true if the current transport mode is properly configured.
        /// </summary>
        public bool IsTransportConfigured
        {
            get
            {
                switch (transportMode)
                {
                    case TransportMode.EditorDirect:
#if UNITY_EDITOR
                        return HasValidServerApiKey && !string.IsNullOrEmpty(TestPlayerId);
#else
                        return false; // EditorDirect not available in builds
#endif
                    case TransportMode.CustomBackend:
                        return HasCustomBackendUrl;
                    case TransportMode.SetInCode:
                        return true; // nothing to configure here: the game calls LoreMindNPC.SetTransport()
                    default:
                        return false;
                }
            }
        }

        #endregion

        #region Internal

        [HideInInspector]
        public bool hasMigratedFromEditorPrefs = false;

        // The SDK version whose one-time upgrade check already ran in this project.
        // Empty in a project updated from an earlier version.
        [HideInInspector]
        [SerializeField] private string upgradeCheckedVersion = "";

        /// <summary>The SDK version whose upgrade check already ran (empty if none).</summary>
        internal string UpgradeCheckedVersion
        {
            get => upgradeCheckedVersion ?? "";
            set => upgradeCheckedVersion = value ?? "";
        }

        #endregion

        #region STT Provider Factory

        /// <summary>
        /// Creates the configured STT provider based on project settings
        /// </summary>
        public Services.ISpeechToTextProvider CreateSTTProvider()
        {
            if (!enableSTT || sttProvider == STTProviderType.None)
                return null;

            switch (sttProvider)
            {
                case STTProviderType.Whisper:
                    #if LOREMIND_WHISPER
                    return new Services.WhisperSpeechToTextAdapter(whisperLanguage);
                    #else
                    LoreMindLogger.LogError(LogCategory.Services,
                        "[LoreMind] Whisper provider selected but Whisper package not installed. " +
                        "Install whisper.unity package or select a different provider.");
                    return null;
                    #endif

                default:
                    return null;
            }
        }

        #endregion


        #region Transport Factory

        /// <summary>
        /// Creates the appropriate transport based on current settings.
        /// Call this once during initialization and reuse the transport instance.
        /// </summary>
        /// <returns>Configured transport, or null if configuration is invalid</returns>
        public ILoreMindTransport CreateTransport()
        {
            return transportMode switch
            {
                TransportMode.EditorDirect => CreateDirectTransport(),
                TransportMode.CustomBackend => CreateCustomBackendTransport(),
                TransportMode.SetInCode => ReportTransportSetInCode(),
                _ => CreateDirectTransport()
            };
        }

        private static ILoreMindTransport ReportTransportSetInCode()
        {
            LoreMindLogger.LogError(LogCategory.Lore,
                "[LoreMindProjectSettings] Transport mode is 'SetInCode', but no transport was set: call " +
                "LoreMindNPC.SetTransport(yourTransport) before the NPC's first request.");
            return null;
        }

        private ILoreMindTransport CreateDirectTransport()
        {
#if UNITY_EDITOR
            string baseUrl = GetBaseUrl();
            return new DirectApiTransport(baseUrl, ServerApiKey, TestPlayerId);
#else
            LoreMindLogger.LogError(LogCategory.Lore,
                "[LoreMindProjectSettings] EditorDirect transport is not available in builds. " +
                "Switch to CustomBackend mode in Project Settings or implement ILoreMindTransport.");
            return null;
#endif
        }

        private ILoreMindTransport CreateCustomBackendTransport()
        {
            if (string.IsNullOrEmpty(customBackendUrl))
            {
                LoreMindLogger.LogError(LogCategory.Lore,
                    "[LoreMindProjectSettings] CustomBackend mode requires a backend URL. " +
                    "Configure it in LoreMind > Control Panel > Project tab.");
                return null;
            }

            return new CustomBackendTransport(customBackendUrl);
        }

        // The last rejected override that was logged, so a bad value is reported once,
        // not on every request.
        [NonSerialized] private string _loggedRejectedBaseUrl;

        /// <summary>
        /// Gets the base URL for the LoreMind API: the validated override in canonical
        /// form, or production when the override is empty or not allowed. Every API
        /// client (runtime and Editor tools) gets its URL from here.
        /// </summary>
        public string GetBaseUrl()
        {
            if (string.IsNullOrWhiteSpace(cloudBaseUrl))
                return LoreMindUrlPolicy.ProductionApiBaseUrl;

            // API keys are sent to this address, so an override must be https (http only
            // for localhost in the Editor and Development Builds, the same rule as the
            // transports). https://docs.unity3d.com/ScriptReference/Debug-isDebugBuild.html
            string problem = LoreMindUrlPolicy.Validate(cloudBaseUrl, allowLoopbackHttp: Debug.isDebugBuild);
            if (problem != null)
            {
                if (_loggedRejectedBaseUrl != cloudBaseUrl)
                {
                    _loggedRejectedBaseUrl = cloudBaseUrl;
                    LoreMindLogger.LogError(LogCategory.Setup,
                        $"[LoreMind] Ignoring the Base URL override '{LoreMindUrlPolicy.RedactForLog(cloudBaseUrl.Trim())}': {problem} " +
                        $"Using {LoreMindUrlPolicy.ProductionApiBaseUrl}.");
                }
                return LoreMindUrlPolicy.ProductionApiBaseUrl;
            }

            return LoreMindUrlPolicy.Canonicalize(cloudBaseUrl);
        }

        #endregion

        #region Singleton Management

        /// <summary>Where the project's settings asset is saved.</summary>
        internal const string SettingsAssetPath = "Assets/LoreMind/Settings/LoreMindProjectSettings.asset";

        private static LoreMindProjectSettings LoadOrCreateSettings()
        {
#if UNITY_EDITOR
            const string settingsPath = SettingsAssetPath;

            // Try to load existing settings
            LoreMindProjectSettings settings = AssetDatabase.LoadAssetAtPath<LoreMindProjectSettings>(settingsPath);

            if (settings == null)
            {
                // Create new settings. A new project has nothing to upgrade.
                settings = CreateInstance<LoreMindProjectSettings>();
                settings.upgradeCheckedVersion = LoreMindVersion.Current;

                // Ensure directory exists
                string directory = System.IO.Path.GetDirectoryName(settingsPath);
                if (!AssetDatabase.IsValidFolder(directory))
                {
                    // Create Settings folder
                    string parentFolder = "Assets/LoreMind";
                    if (!AssetDatabase.IsValidFolder(parentFolder))
                    {
                        AssetDatabase.CreateFolder("Assets", "LoreMind");
                    }
                    AssetDatabase.CreateFolder(parentFolder, "Settings");
                }

                // Save asset
                AssetDatabase.CreateAsset(settings, settingsPath);
                AssetDatabase.SaveAssets();

                LoreMindLogger.LogDebug(LogCategory.Setup, $"Created new project settings at {settingsPath}");

                // Attempt migration from EditorPrefs
                MigrateFromEditorPrefs(settings);
            }

            return settings;
#else
            // In builds, the settings SO is loaded via PreloadedAssets and self-registers in OnEnable.
            // This fallback should rarely be needed.
            var found = Resources.FindObjectsOfTypeAll<LoreMindProjectSettings>();
            if (found.Length > 0)
                return found[0];

            LoreMindLogger.LogError(LogCategory.Setup,
                "[LoreMind] LoreMindProjectSettings not found at runtime. " +
                "Ensure the LoreMind package is properly imported. " +
                "The settings asset should be automatically included in builds.");
            return null;
#endif
        }

#if UNITY_EDITOR
        /// <summary>
        /// Migrate existing EditorPrefs values to new ScriptableObject settings.
        /// Only runs once per settings asset to preserve legacy user preferences.
        /// </summary>
        /// <param name="settings">Settings instance to migrate preferences into</param>
        internal static void MigrateFromEditorPrefs(LoreMindProjectSettings settings)
        {
            if (settings.hasMigratedFromEditorPrefs)
                return;

            bool migratedAny = false;

            // The legacy microphone device name is not migrated: it names hardware on
            // one machine and does not belong in a settings asset shared through version control.

            // Show gizmos
            if (EditorPrefs.HasKey("LoreMind_ShowGizmos"))
            {
                settings.showGizmosByDefault = EditorPrefs.GetBool("LoreMind_ShowGizmos", true);
                migratedAny = true;
            }

            // Log level
            if (EditorPrefs.HasKey("LoreMind_LogLevel"))
            {
                int logLevel = EditorPrefs.GetInt("LoreMind_LogLevel", 2);
                settings.defaultLogLevel = (LogLevel)logLevel;
                migratedAny = true;
            }

            if (migratedAny)
            {
                settings.hasMigratedFromEditorPrefs = true;
                settings.Save();

                LoreMindLogger.LogDebug(LogCategory.Setup, "Migrated settings from EditorPrefs to LoreMindProjectSettings.asset");

                // Moved, not copied, like the per-project keys in LoreMindEditorPrefs:
                // the machine-wide values must not follow into other projects.
                // https://docs.unity3d.com/ScriptReference/EditorPrefs.DeleteKey.html
                EditorPrefs.DeleteKey("LoreMind_ShowGizmos");
                EditorPrefs.DeleteKey("LoreMind_LogLevel");
            }
        }

        /// <summary>
        /// Save settings to disk
        /// </summary>
        public void Save()
        {
            EditorUtility.SetDirty(this);
            // Saves only this asset, not every dirty asset in the project
            // https://docs.unity3d.com/ScriptReference/AssetDatabase.SaveAssetIfDirty.html
            if (EditorUtility.IsPersistent(this))
                AssetDatabase.SaveAssetIfDirty(this);
            LoreMindLogger.RefreshLogLevel();
        }

        /// <summary>
        /// Reset all settings to factory defaults (preserves API keys)
        /// </summary>
        public void ResetToFactoryDefaults()
        {
            // Project config - preserve API keys, only reset URL
            cloudBaseUrl = "";

            // Transport config - reset to EditorDirect (safe default)
            transportMode = TransportMode.EditorDirect;
            customBackendUrl = "";

            // Voice input (optional)
            enableSTT = false;
            sttProvider = STTProviderType.None;
            whisperLanguage = "";
            defaultMicrophoneDevice = "";
            defaultAudioProvider = AudioProviderType.UnityMicrophone;
            defaultSampleRate = 16000;
            defaultMaxRecordingSeconds = 30;

            // Debug
            defaultLogLevel = LogLevel.Errors;
            showGizmosByDefault = false;
            enableMonitoringByDefault = false;
            showDebugGUIByDefault = false;

            Save();
            LoreMindLogger.LogDebug(LogCategory.Setup, "Reset settings to factory defaults (API keys preserved)");
        }
#endif

        #endregion
    }
}
