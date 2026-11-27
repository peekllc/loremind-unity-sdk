#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;
using Peek.LoreMind.Core;
using Peek.LoreMind.Cloud;
using Peek.LoreMind.Cloud.Data;
using Peek.LoreMind.Editor.Scanner;
using Peek.LoreMind.Editor.Updates;
using Peek.LoreMind.Voice;
#if LOREMIND_WHISPER
using Whisper;
#endif

namespace Peek.LoreMind.Editor
{
    /// <summary>
    /// Main control panel for LoreMind configuration.
    /// Access via: Window > LoreMind > Control Panel
    /// </summary>
    public class LoreMindControlPanel : EditorWindow
    {
        #region Constants

        private const string WINDOW_TITLE = "LoreMind";
        private const float MIN_WIDTH = 450f;
        private const float MIN_HEIGHT = 500f;

        #endregion

        #region Tab Definitions

        private enum Tab
        {
            Project,
            EntityMinds,
            TestPlayers,
            NPCs,
            Scanner,
            Voice,
            Settings
        }

        private static readonly string[] TabNames = { "Project", "Entity Minds", "Test Players", "NPCs", "Scanner", "Voice", "Settings" };

        #endregion

        #region State

        private Tab _currentTab = Tab.Project;
        private Vector2 _scrollPosition;
        private Vector2 _entityMindsScrollPosition;
        private Vector2 _npcListScrollPosition;

        // Entity Mind selection
        private int _selectedEntityMindIndex = -1;
        private string _entityMindSearchFilter = "";

        // Loading states
        private static bool _isLoadingEntityMinds = false;
        private static string _entityMindsLoadError = null;

        // API clients
        private EditorApiClient _editorApiClient;

        // Cancels this window's requests when it closes (OnDisable)
        private System.Threading.CancellationTokenSource _windowCancellation = new System.Threading.CancellationTokenSource();

        // Cached data
        private EntityMindCache EntityMindCache => EntityMindCache.Instance;
        private LoreMindNPC[] _cachedNPCs;
        private float _lastNPCCacheTime;

        // Test input
        private string _testInput = "Hello! What can you tell me about this place?";

        // Test Players state
        private Vector2 _testPlayersScrollPosition;
        private int _selectedTestPlayerIndex = -1;
        private static bool _isLoadingTestPlayers = false;
        private static string _testPlayersLoadError = null;
        private List<TestPlayerInfo> _cachedTestPlayers = new List<TestPlayerInfo>();

        // Test player form state (unused fields removed — creation is dashboard-only)

        // Architecture info foldout
        private bool _showArchitectureInfo = false;

        // Memory viewing
        private MemoryInfo[] _selectedPlayerMemories = null;
        private bool _isLoadingMemories = false;
        private string _memoryLoadError = null;

        // Third-party licenses viewer

        // Lore Sync state
        private bool _isSyncingLore = false;
        private string _syncLoreError = null;
        private string _syncLoreProgress = null;
        private LoreMindSync.SyncResult _lastSyncResult = null;

        // Updates (Settings tab)
        private LoreMindUpdateCheck.Result _updateCheckResult;
        private bool _isCheckingForUpdates;

        #endregion

        #region Styles

        private GUIStyle _headerStyle;
        private GUIStyle _sectionBoxStyle;
        private GUIStyle _statusBoxStyle;
        private GUIStyle _listItemStyle;
        private GUIStyle _selectedListItemStyle;
        private GUIStyle _previewNameStyle;
        private GUIStyle _fieldLabelStyle;

        private Color _connectedColor = new Color(0.3f, 0.8f, 0.3f);
        private Color _warningColor = new Color(0.9f, 0.7f, 0.2f);
        private Color _errorColor = new Color(0.8f, 0.3f, 0.3f);
        private Color _inactiveColor = new Color(0.5f, 0.5f, 0.5f);

        #endregion

        #region Menu Items

        [MenuItem("Window/LoreMind/Control Panel", priority = 100)]
        public static void ShowWindow()
        {
            var window = GetWindow<LoreMindControlPanel>(WINDOW_TITLE);
            window.minSize = new Vector2(MIN_WIDTH, MIN_HEIGHT);
            window.Show();
        }

        /// <summary>Opens the Control Panel on the Project tab (API keys, transport mode).</summary>
        internal static void ShowProjectTab()
        {
            var window = GetWindow<LoreMindControlPanel>(WINDOW_TITLE);
            window.minSize = new Vector2(MIN_WIDTH, MIN_HEIGHT);
            window._currentTab = Tab.Project;
            window.Show();
            window.Repaint();
        }

        [MenuItem("Window/LoreMind/Sync Lore Data", priority = 200)]
        public static void SyncLoreDataMenuItem()
        {
            var window = GetWindow<LoreMindControlPanel>(WINDOW_TITLE);
            window.minSize = new Vector2(MIN_WIDTH, MIN_HEIGHT);
            window.Show();
            window.StartLoreSync();
        }

        // Note: Menu items for these are in LoreMindSetupWizard.cs
        // These are kept as internal helpers for the Control Panel UI

        private static void AddNPCToScene()
        {
            var go = new GameObject("LoreMind NPC");
            go.AddComponent<LoreMindNPC>();
            Selection.activeGameObject = go;
            Undo.RegisterCreatedObjectUndo(go, "Create LoreMind NPC");
            EditorGUIUtility.PingObject(go);
        }

        private static void AddPlayerVoiceInputToScene()
        {
            var go = new GameObject("Player Voice Input");
            go.AddComponent<MicrophoneInputHandler>();
            go.AddComponent<SpeechCaptureController>();
            go.AddComponent<LoreMindVoiceInput>();
            Selection.activeGameObject = go;
            Undo.RegisterCreatedObjectUndo(go, "Create Player Voice Input");
            EditorGUIUtility.PingObject(go);
        }

#if LOREMIND_WHISPER
        private static void AddWhisperManagerToScene()
        {
            var existing = UnityEngine.Object.FindFirstObjectByType<WhisperManager>();
            if (existing != null)
            {
                Selection.activeGameObject = existing.gameObject;
                EditorGUIUtility.PingObject(existing.gameObject);
                return;
            }

            var go = new GameObject("Whisper Manager");
            go.AddComponent<WhisperManager>();
            Selection.activeGameObject = go;
            Undo.RegisterCreatedObjectUndo(go, "Create Whisper Manager");
            EditorGUIUtility.PingObject(go);

            LoreMindLogger.LogDebug(LogCategory.Setup,
                "Created Whisper Manager. Select a model in the Inspector.");
        }
#endif

        private static void DrawSceneCheckIcon(bool isPresent)
        {
            var prevColor = GUI.color;
            GUI.color = isPresent ? new Color(0.3f, 0.8f, 0.3f) : new Color(0.8f, 0.3f, 0.3f);
            GUILayout.Label(isPresent ? "\u2713" : "\u2717", GUILayout.Width(20));
            GUI.color = prevColor;
        }

        private static void OpenDocumentation()
        {
            Application.OpenURL("https://loremind.peekgames.dev/docs/unity-sdk");
        }

        #endregion

        #region Unity Lifecycle

        private void OnEnable()
        {
            if (_windowCancellation == null || _windowCancellation.IsCancellationRequested)
            {
                _windowCancellation?.Dispose();
                _windowCancellation = new System.Threading.CancellationTokenSource();
            }

            RefreshNPCCache();

            var settings = LoreMindProjectSettings.Instance;
            if (settings != null && settings.IsEditorConfigured)
            {
                // Auto-fetch Entity Minds if needed
                if (EntityMindCache.NeedsRefresh())
                {
                    FetchEntityMindsAsync();
                }

                // Auto-fetch Test Players
                if (_cachedTestPlayers.Count == 0)
                {
                    FetchTestPlayersAsync();
                }
            }
        }

        private void OnDisable()
        {
            // Abort requests still running for this window (memories, test players)
            _windowCancellation?.Cancel();
        }

        private void OnGUI()
        {
            InitializeStyles();

            // Tab bar
            DrawTabBar();

            DrawUpdateBanner();

            EditorGUILayout.Space(8);

            // Content wrapper with horizontal padding
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(8);  // left margin
            EditorGUILayout.BeginVertical();

            // Tab content
            _scrollPosition = EditorGUILayout.BeginScrollView(_scrollPosition);

            switch (_currentTab)
            {
                case Tab.Project:
                    DrawProjectTab();
                    break;
                case Tab.EntityMinds:
                    DrawEntityMindsTab();
                    break;
                case Tab.TestPlayers:
                    DrawTestPlayersTab();
                    break;
                case Tab.NPCs:
                    DrawNPCsTab();
                    break;
                case Tab.Scanner:
                    ScannerTab.DrawTab(this);
                    break;
                case Tab.Voice:
                    DrawVoiceTab();
                    break;
                case Tab.Settings:
                    DrawSettingsTab();
                    break;
            }

            EditorGUILayout.EndScrollView();

            EditorGUILayout.EndVertical();
            GUILayout.Space(4);  // right margin (slightly less — scroll bar lives here)
            EditorGUILayout.EndHorizontal();

            // Repaint while loading or downloading
            if (_isLoadingEntityMinds || _isLoadingTestPlayers || _isLoadingMemories ||
                _whisperState.isDownloading || _isSyncingLore)
            {
                Repaint();
            }
        }

        private void OnFocus()
        {
            RefreshNPCCache();
        }

        private void OnHierarchyChange()
        {
            RefreshNPCCache();
            Repaint();
        }

        #endregion

        #region Style Initialization

        private void InitializeStyles()
        {
            // Recreate styles that derive from EditorStyles - they become stale after domain reload
            _headerStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 13,
                margin = new RectOffset(0, 0, 16, 4)
            };

            _sectionBoxStyle = new GUIStyle(EditorStyles.helpBox)
            {
                padding = new RectOffset(16, 16, 12, 12),
                margin = new RectOffset(0, 0, 4, 8)
            };

            _statusBoxStyle = new GUIStyle(EditorStyles.helpBox)
            {
                padding = new RectOffset(16, 16, 12, 12),
                margin = new RectOffset(0, 0, 0, 8)
            };

            _listItemStyle = new GUIStyle(EditorStyles.helpBox)
            {
                padding = new RectOffset(12, 12, 8, 8),
                margin = new RectOffset(0, 0, 2, 4)
            };

            _selectedListItemStyle = new GUIStyle(_listItemStyle);
            var bgColor = EditorGUIUtility.isProSkin
                ? new Color(0.18f, 0.30f, 0.50f)  // blue accent blended with dark editor bg
                : new Color(0.30f, 0.50f, 0.72f); // blue accent for light skin

            var tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, bgColor);
            tex.Apply();
            _selectedListItemStyle.normal.background = tex;

            _previewNameStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 14,
                margin = new RectOffset(0, 0, 0, 8)
            };

            _fieldLabelStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 12
            };
        }

        #endregion

        #region Tab Bar

        private void DrawTabBar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

            for (int i = 0; i < TabNames.Length; i++)
            {
                Tab tab = (Tab)i;
                bool isSelected = _currentTab == tab;

                // Voice tab indicator
                string tabName = TabNames[i];
                if (tab == Tab.Voice)
                {
                    tabName = "Voice (Optional)";
                }

                if (GUILayout.Toggle(isSelected, tabName, EditorStyles.toolbarButton))
                {
                    if (_currentTab != tab)
                    {
                        _currentTab = tab;
                        _scrollPosition = Vector2.zero;
                    }
                }
            }

            EditorGUILayout.EndHorizontal();
        }

        #endregion

        #region Project Tab

        private void DrawProjectTab()
        {
            var settings = LoreMindProjectSettings.Instance;

            // Connection status
            DrawConnectionStatus(settings);

            EditorGUILayout.Space(16);

            // Project configuration
            EditorGUILayout.LabelField("Project Configuration", _headerStyle);
            EditorGUILayout.BeginVertical(_sectionBoxStyle);

            // Editor API Key (always needed for editor tools)
            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginChangeCheck();
            string newApiKey = EditorGUILayout.PasswordField(
                new GUIContent("Editor API Key", "Editor API key (sk_editor_*) for Unity Editor tools (fetching Entity Minds, etc.)"),
                settings.EditorApiKey);

            if (EditorGUI.EndChangeCheck() && newApiKey != settings.EditorApiKey)
            {
                settings.EditorApiKey = newApiKey;

                // Invalidate client when API key changes
                InvalidateEditorApiClient();
            }

            if (GUILayout.Button("Get Key", GUILayout.Width(100)))
            {
                Application.OpenURL(GetDashboardUrl() + "/projects");
            }
            EditorGUILayout.EndHorizontal();

            // Server API Key - Editor Testing
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Editor Testing", EditorStyles.miniBoldLabel);
            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginChangeCheck();
            string newServerApiKey = EditorGUILayout.PasswordField(
                new GUIContent("Server API Key",
                    "Server API key (sk_server_*) for testing NPC interactions in the Editor.\n\n" +
                    "This key is NEVER included in builds.\n\n" +
                    "In production, your game server handles LoreMind API calls."),
                settings.ServerApiKey);

            if (EditorGUI.EndChangeCheck() && newServerApiKey != settings.ServerApiKey)
            {
                settings.ServerApiKey = newServerApiKey;
            }

            if (GUILayout.Button("Get Key", GUILayout.Width(100)))
            {
                Application.OpenURL(GetDashboardUrl() + "/projects");
            }
            EditorGUILayout.EndHorizontal();

            // Test Player Selection
            DrawTestPlayerSelector();

            EditorGUILayout.Space(8);

            // Transport Mode Configuration
            DrawTransportModeSelector(settings);

            // Status indicators
            EditorGUILayout.Space(4);
            DrawConfigurationStatus(settings);

            // Validate button
            EditorGUILayout.Space(4);
            EditorGUI.BeginDisabledGroup(!settings.IsEditorConfigured || _isLoadingEntityMinds);
            if (GUILayout.Button(_isLoadingEntityMinds ? "Validating..." : "Validate Configuration", GUILayout.Height(28)))
            {
                FetchEntityMindsAsync();
            }
            EditorGUI.EndDisabledGroup();

            // Help text
            if (!settings.IsEditorConfigured)
            {
                EditorGUILayout.HelpBox(
                    "Enter your Editor API Key from the LoreMind dashboard to enable Unity Editor integration.",
                    MessageType.Info);
            }
            else if (!settings.HasValidServerApiKey)
            {
                EditorGUILayout.HelpBox(
                    "Add a Server API Key to test NPC conversations in Play Mode.\n" +
                    "This key is for Editor testing only - it's never included in builds.",
                    MessageType.Info);
            }

            DrawArchitectureInfo();

            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(16);

            // Quick Actions
            EditorGUILayout.LabelField("Quick Actions", _headerStyle);
            EditorGUILayout.BeginVertical(_sectionBoxStyle);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Add NPC to Scene", GUILayout.Height(28)))
            {
                AddNPCToScene();
            }
            if (GUILayout.Button("Open Dashboard", GUILayout.Height(28)))
            {
                Application.OpenURL(GetDashboardUrl());
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(4);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Refresh Entity Minds", GUILayout.Height(28)))
            {
                FetchEntityMindsAsync();
            }
            if (GUILayout.Button("Documentation", GUILayout.Height(28)))
            {
                OpenDocumentation();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(16);

            // Lore Sync
            DrawLoreSyncSection();

            EditorGUILayout.Space(16);

            // Getting Started
            DrawGettingStarted();
        }

        private void DrawConnectionStatus(LoreMindProjectSettings settings)
        {
            bool isConfigured = settings?.IsEditorConfigured ?? false;
            bool hasValidated = EntityMindCache.Instance.LastSyncedAt > DateTime.MinValue;
            bool hasError = !string.IsNullOrEmpty(_entityMindsLoadError);

            EditorGUILayout.BeginVertical(_statusBoxStyle);

            EditorGUILayout.BeginHorizontal();

            // Status indicator — reflects actual state, not stale cache
            Color statusColor;
            string statusText;

            if (!isConfigured)
            {
                statusColor = _errorColor;
                statusText = "Not Configured";
            }
            else if (_isLoadingEntityMinds)
            {
                statusColor = _warningColor;
                statusText = "Validating...";
            }
            else if (hasError)
            {
                statusColor = _errorColor;
                statusText = "Error";
            }
            else if (hasValidated)
            {
                statusColor = _connectedColor;
                statusText = "Ready";
            }
            else
            {
                statusColor = _warningColor;
                statusText = "Not Validated";
            }

            var prevColor = GUI.color;
            GUI.color = statusColor;
            EditorGUILayout.LabelField(statusText, EditorStyles.boldLabel, GUILayout.Width(120));
            GUI.color = prevColor;

            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            if (!isConfigured)
            {
                EditorGUILayout.HelpBox("Enter your Editor API Key to connect to LoreMind", MessageType.Info);
            }
            else if (_isLoadingEntityMinds)
            {
                EditorGUILayout.HelpBox("Loading Entity Minds...", MessageType.Info);
            }
            else if (hasError)
            {
                EditorGUILayout.HelpBox(_entityMindsLoadError, MessageType.Error);
            }
            else if (hasValidated)
            {
                EditorGUILayout.LabelField($"Entity Minds: {EntityMindCache.Instance.Count}", EditorStyles.miniLabel);
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawConfigurationStatus(LoreMindProjectSettings settings)
        {
            EditorGUILayout.BeginHorizontal();

            // Editor API Key status (always needed)
            DrawStatusIndicator(settings.HasValidEditorApiKey, "Editor Key");

            GUILayout.Space(16);
            DrawStatusIndicator(settings.HasValidServerApiKey, "Server Key");

            GUILayout.Space(16);
            DrawStatusIndicator(!string.IsNullOrEmpty(settings.TestPlayerId), "Player ID");

            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
        }

        private void DrawStatusIndicator(bool isValid, string label)
        {
            var originalColor = GUI.color;
            GUI.color = isValid ? _connectedColor : _inactiveColor;
            GUILayout.Label("\u25CF", GUILayout.Width(14)); // Unicode bullet point
            GUI.color = originalColor;
            GUILayout.Label(label, GUILayout.Width(100));
        }

        private void DrawTestPlayerSelector()
        {
            var settings = LoreMindProjectSettings.Instance;

            EditorGUILayout.LabelField("Test Player", EditorStyles.boldLabel);

            // Handle case when no test players exist
            if (_cachedTestPlayers.Count == 0)
            {
                EditorGUILayout.BeginHorizontal();

                EditorGUILayout.LabelField("No test players", EditorStyles.miniLabel);

                // Refresh button
                EditorGUI.BeginDisabledGroup(_isLoadingTestPlayers);
                if (GUILayout.Button(_isLoadingTestPlayers ? "..." : "\u21BB", GUILayout.Width(30)))
                {
                    FetchTestPlayersAsync();
                }
                EditorGUI.EndDisabledGroup();

                // Open dashboard to create
                if (GUILayout.Button("Create", GUILayout.Width(60)))
                {
                    Application.OpenURL(GetDashboardUrl() + "/lore/playground");
                }

                EditorGUILayout.EndHorizontal();

                if (!_isLoadingTestPlayers)
                {
                    EditorGUILayout.HelpBox(
                        "Create a test player in the LoreMind dashboard, then click Refresh.",
                        MessageType.Info);
                }
                return;
            }

            // Build dropdown options from test players only
            var options = _cachedTestPlayers.Select(p => p.name).ToArray();

            // Find current selection
            int currentIndex = 0;
            if (!string.IsNullOrEmpty(settings.SelectedTestPlayerDbId))
            {
                var index = _cachedTestPlayers.FindIndex(p => p.id == settings.SelectedTestPlayerDbId);
                if (index >= 0)
                {
                    currentIndex = index;
                }
            }

            EditorGUILayout.BeginHorizontal();

            EditorGUI.BeginChangeCheck();
            int newIndex = EditorGUILayout.Popup(currentIndex, options);
            if (EditorGUI.EndChangeCheck())
            {
                var selectedPlayer = _cachedTestPlayers[newIndex];
                settings.UseCustomPlayerId = false;
                settings.SelectedTestPlayerDbId = selectedPlayer.id;
                settings.TestPlayerId = selectedPlayer.playerId;
            }

            // Refresh button
            EditorGUI.BeginDisabledGroup(_isLoadingTestPlayers);
            if (GUILayout.Button(_isLoadingTestPlayers ? "..." : "\u21BB", GUILayout.Width(30)))
            {
                FetchTestPlayersAsync();
            }
            EditorGUI.EndDisabledGroup();

            // Manage button
            if (GUILayout.Button("Manage", GUILayout.Width(60)))
            {
                _currentTab = Tab.TestPlayers;
                _scrollPosition = Vector2.zero;
            }

            EditorGUILayout.EndHorizontal();

            // Show selected player details
            if (currentIndex >= 0 && currentIndex < _cachedTestPlayers.Count)
            {
                var selectedPlayer = _cachedTestPlayers[currentIndex];
                EditorGUILayout.LabelField($"Player ID: {selectedPlayer.playerId}", EditorStyles.miniLabel);
                EditorGUILayout.LabelField($"Memories: {selectedPlayer.memoryCount}", EditorStyles.miniLabel);
            }
        }

        private void DrawTransportModeSelector(LoreMindProjectSettings settings)
        {
            EditorGUILayout.LabelField("Transport Mode", EditorStyles.boldLabel);

            // Transport mode dropdown
            EditorGUILayout.BeginHorizontal();

            EditorGUI.BeginChangeCheck();
            var newTransportMode = (Cloud.TransportMode)EditorGUILayout.EnumPopup(
                new GUIContent("", "How NPC requests are routed"),
                settings.transportMode);

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(settings, "Change Transport Mode");
                settings.transportMode = newTransportMode;
                settings.Save();
            }

            // Help button
            if (GUILayout.Button("?", GUILayout.Width(22)))
            {
                EditorUtility.DisplayDialog("Transport Modes",
                    "EditorDirect\n" +
                    "Direct API calls using your Server Key. Only works in Unity Editor - ideal for rapid prototyping.\n\n" +
                    "CustomBackend\n" +
                    "Routes requests through your backend URL. Works in both Editor and builds. " +
                    "Your backend adds authentication and forwards to LoreMind API.\n\n" +
                    "SetInCode\n" +
                    "Your code creates the transport (for example a CustomBackendTransport with a player token " +
                    "provider, or your own ILoreMindTransport) and passes it to LoreMindNPC.SetTransport(). " +
                    "Works in both Editor and builds.\n\n" +
                    "For production games, use CustomBackend or SetInCode with your game server. " +
                    "A game client build in EditorDirect mode fails.",
                    "OK");
            }

            EditorGUILayout.EndHorizontal();

            // Mode-specific UI
            if (settings.transportMode == Cloud.TransportMode.EditorDirect)
            {
                EditorGUILayout.HelpBox(
                    "EditorDirect is for prototyping only: a game client build in this mode fails.\n" +
                    "In production, use CustomBackend or SetInCode with your server.",
                    MessageType.Info);
            }
            else if (settings.transportMode == Cloud.TransportMode.SetInCode)
            {
                EditorGUILayout.HelpBox(
                    "Call LoreMindNPC.SetTransport(yourTransport) before each NPC's first request. " +
                    "An NPC without a transport answers with CONFIG_ERROR.",
                    MessageType.Info);
            }
            else if (settings.transportMode == Cloud.TransportMode.CustomBackend)
            {
                // Backend URL field
                EditorGUILayout.BeginHorizontal();

                EditorGUI.BeginChangeCheck();
                string newBackendUrl = EditorGUILayout.TextField(
                    new GUIContent("Backend URL", "Your backend endpoint that proxies to LoreMind API"),
                    settings.customBackendUrl);

                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(settings, "Change Backend URL");
                    settings.customBackendUrl = newBackendUrl;
                    settings.Save();
                }

                EditorGUILayout.EndHorizontal();

                if (string.IsNullOrEmpty(settings.customBackendUrl))
                {
                    EditorGUILayout.HelpBox(
                        "Enter your backend URL to enable CustomBackend mode.",
                        MessageType.Warning);
                }
                else
                {
                    // Test connection button
                    if (GUILayout.Button("Test Connection", GUILayout.Height(24)))
                    {
                        TestBackendConnection(settings.customBackendUrl);
                    }
                }
            }
        }

        private async void TestBackendConnection(string backendUrl)
        {
            EditorUtility.DisplayProgressBar("Testing Connection", "Connecting to backend...", 0.5f);

            try
            {
                using (var request = UnityWebRequest.Get(backendUrl))
                {
                    request.timeout = 10;
                    var operation = request.SendWebRequest();

                    while (!operation.isDone)
                    {
                        await Task.Yield();
                    }

                    EditorUtility.ClearProgressBar();

                    // Any HTTP response means the backend is reachable.
                    // Only connection/network errors indicate the server is down.
                    // We don't check specific status codes because every game's
                    // backend will return different codes for unauthenticated requests.
                    if (request.result == UnityWebRequest.Result.ConnectionError)
                    {
                        EditorUtility.DisplayDialog("Connection Test",
                            $"Backend connection failed.\n\nURL: {backendUrl}\nError: {request.error}",
                            "OK");
                    }
                    else
                    {
                        EditorUtility.DisplayDialog("Connection Test",
                            $"Backend is reachable!\n\nURL: {backendUrl}\nResponse Code: {request.responseCode}",
                            "OK");
                    }
                }
            }
            catch (Exception ex)
            {
                EditorUtility.ClearProgressBar();
                EditorUtility.DisplayDialog("Connection Test",
                    $"Connection test failed.\n\nError: {ex.Message}",
                    "OK");
            }
        }

        private void DrawArchitectureInfo()
        {
            EditorGUILayout.Space(8);
            _showArchitectureInfo = EditorGUILayout.Foldout(_showArchitectureInfo,
                "Production Setup", true, EditorStyles.foldoutHeader);

            if (!_showArchitectureInfo) return;

            EditorGUILayout.BeginVertical(_sectionBoxStyle);

            EditorGUILayout.HelpBox(
                "EDITOR TESTING (Now)\n" +
                "  Unity Editor → LoreMind API\n" +
                "  Server Key in this project's UserSettings/ folder, never in builds\n\n" +
                "PRODUCTION (Your Released Game)\n" +
                "  Game Client → Your Backend → LoreMind API\n" +
                "  Server Key in your backend's environment",
                MessageType.None);

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Your Backend Options", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "Using a BaaS? (PlayFab, UGS, Nakama, Firebase, Beamable)\n" +
                "  → Add a Cloud Function that proxies to LoreMind\n\n" +
                "Running your own backend? (Node.js, .NET, Python)\n" +
                "  → Add an endpoint that proxies to LoreMind\n\n" +
                "No backend yet?\n" +
                "  → A serverless function is all you need",
                EditorStyles.wordWrappedLabel);

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Your Backend's Job", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "1. Verify the player's session token (your auth layer)\n" +
                "2. Take the player ID from that token, never from the request body\n" +
                "3. Limit how often each player can call\n" +
                "4. Add the Server API Key (from an environment variable)\n" +
                "5. Forward the request to LoreMind and return the response",
                EditorStyles.wordWrappedLabel);

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField(
                "LoreMind enforces your project's rate limits and credits. Stopping abuse by individual players " +
                "(authentication, per-player limits) is your backend's job.",
                EditorStyles.miniLabel);

            EditorGUILayout.Space(8);
            if (GUILayout.Button("Backend Setup Guide", GUILayout.Height(24)))
            {
                Application.OpenURL("https://loremind.peekgames.dev/docs/unity-sdk/backend-setup");
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawGettingStarted()
        {
            EditorGUILayout.LabelField("Getting Started", _headerStyle);
            EditorGUILayout.BeginVertical(_sectionBoxStyle);

            EditorGUILayout.LabelField("Setup", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("1. Enter your Editor API Key (sk_editor_*) - for Unity tools");
            EditorGUILayout.LabelField("2. Enter your Server API Key (sk_server_*) - for testing");
            EditorGUILayout.LabelField("3. Select a Test Player");
            EditorGUILayout.LabelField("4. Click 'Validate Configuration'");

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Add NPCs", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("5. Add LoreMindNPC components to your scene");
            EditorGUILayout.LabelField("6. Select Entity Minds for each NPC");
            EditorGUILayout.LabelField("7. Call npc.RespondAsync(\"player text\")");

            EditorGUILayout.Space(8);
            EditorGUILayout.HelpBox(
                "The Server API Key is for Editor testing only. Before shipping, " +
                "your game server must handle LoreMind API calls.",
                MessageType.Warning);

            EditorGUILayout.EndVertical();
        }

        #endregion

        #region Entity Minds Tab

        private void DrawEntityMindsTab()
        {
            var settings = LoreMindProjectSettings.Instance;

            if (settings == null || !settings.IsEditorConfigured)
            {
                EditorGUILayout.HelpBox("Configure your Editor API Key in the Project tab first.", MessageType.Warning);
                return;
            }

            // Header with refresh
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Entity Minds", _headerStyle);
            GUILayout.FlexibleSpace();

            EditorGUI.BeginDisabledGroup(_isLoadingEntityMinds);
            if (GUILayout.Button(_isLoadingEntityMinds ? "Loading..." : "Refresh", GUILayout.Width(80)))
            {
                FetchEntityMindsAsync();
            }
            EditorGUI.EndDisabledGroup();

            if (GUILayout.Button("+ New", GUILayout.Width(60)))
            {
                Application.OpenURL(GetDashboardUrl() + "/lore/minds");
            }
            EditorGUILayout.EndHorizontal();

            // Error display
            if (!string.IsNullOrEmpty(_entityMindsLoadError))
            {
                EditorGUILayout.HelpBox(_entityMindsLoadError, MessageType.Error);
            }

            // Search
            _entityMindSearchFilter = EditorGUILayout.TextField(_entityMindSearchFilter, EditorStyles.toolbarSearchField);

            EditorGUILayout.Space(8);

            var minds = EntityMindCache.GetAll();
            if (minds.Count == 0)
            {
                if (_isLoadingEntityMinds)
                {
                    EditorGUILayout.HelpBox("Loading Entity Minds...", MessageType.Info);
                }
                else
                {
                    EditorGUILayout.HelpBox("No Entity Minds found. Create them in the dashboard.", MessageType.Info);
                }
                return;
            }

            // Filter
            if (!string.IsNullOrEmpty(_entityMindSearchFilter))
            {
                minds = minds.Where(m =>
                    m.entityName.IndexOf(_entityMindSearchFilter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (m.role?.IndexOf(_entityMindSearchFilter, StringComparison.OrdinalIgnoreCase) ?? -1) >= 0
                ).ToList();
            }

            EditorGUILayout.LabelField($"{minds.Count} Entity Minds", EditorStyles.miniLabel);

            // Split view: list + preview
            EditorGUILayout.BeginHorizontal();

            // List
            EditorGUILayout.BeginVertical(GUILayout.Width(position.width * 0.35f));
            _entityMindsScrollPosition = EditorGUILayout.BeginScrollView(_entityMindsScrollPosition, GUILayout.Height(300));

            for (int i = 0; i < minds.Count; i++)
            {
                var mind = minds[i];
                bool isSelected = i == _selectedEntityMindIndex;

                var style = isSelected ? _selectedListItemStyle : _listItemStyle;
                EditorGUILayout.BeginHorizontal(style);

                if (GUILayout.Button(mind.entityName, EditorStyles.label))
                {
                    _selectedEntityMindIndex = i;
                }

                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();

            GUILayout.Space(8);

            // Preview
            EditorGUILayout.BeginVertical();
            DrawEntityMindPreview(minds);
            EditorGUILayout.EndVertical();

            EditorGUILayout.EndHorizontal();
        }

        private void DrawEntityMindPreview(List<EntityMindInfo> minds)
        {
            if (_selectedEntityMindIndex < 0 || _selectedEntityMindIndex >= minds.Count)
            {
                EditorGUILayout.HelpBox("Select an Entity Mind to preview", MessageType.Info);
                return;
            }

            var mind = minds[_selectedEntityMindIndex];

            // Name
            EditorGUILayout.LabelField(mind.entityName, _previewNameStyle);

            // Details — two-column key-value layout
            if (!string.IsNullOrEmpty(mind.role))
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField("Role", _fieldLabelStyle, GUILayout.Width(120));
                EditorGUILayout.LabelField(mind.role, EditorStyles.wordWrappedLabel);
                EditorGUILayout.EndHorizontal();
                GUILayout.Space(4);
            }

            if (!string.IsNullOrEmpty(mind.personality))
            {
                EditorGUILayout.LabelField("Personality", _fieldLabelStyle);
                EditorGUILayout.LabelField(mind.personality, EditorStyles.wordWrappedLabel);
                GUILayout.Space(4);
            }

            if (!string.IsNullOrEmpty(mind.speakingStyle))
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField("Speaking Style", _fieldLabelStyle, GUILayout.Width(120));
                EditorGUILayout.LabelField(mind.speakingStyle, EditorStyles.wordWrappedLabel);
                EditorGUILayout.EndHorizontal();
                GUILayout.Space(4);
            }

            if (mind.knowledgeTags != null && mind.knowledgeTags.Length > 0)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField("Knowledge", _fieldLabelStyle, GUILayout.Width(120));
                EditorGUILayout.LabelField(string.Join(", ", mind.knowledgeTags), EditorStyles.wordWrappedLabel);
                EditorGUILayout.EndHorizontal();
            }

            GUILayout.Space(16);

            // Actions — compact, left-aligned
            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button("Add to Scene", GUILayout.Width(90)))
            {
                var go = new GameObject($"NPC_{mind.entityName.Replace(" ", "_")}");
                var npc = go.AddComponent<LoreMindNPC>();
                npc.EntityMindId = mind.id;
                Selection.activeGameObject = go;
                Undo.RegisterCreatedObjectUndo(go, "Create LoreMind NPC");
                EditorGUIUtility.PingObject(go);
            }

            if (GUILayout.Button("Test", GUILayout.Width(50)))
            {
                Application.OpenURL($"{GetDashboardUrl()}/lore/playground?mindId={UnityWebRequest.EscapeURL(mind.id)}");
            }

            if (GUILayout.Button("Edit", GUILayout.Width(50)))
            {
                Application.OpenURL($"{GetDashboardUrl()}/lore/minds");
            }

            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
        }

        #endregion

        #region Test Players Tab

        private void DrawTestPlayersTab()
        {
            var settings = LoreMindProjectSettings.Instance;

            if (settings == null || !settings.IsEditorConfigured)
            {
                EditorGUILayout.HelpBox("Configure your Editor API Key in the Project tab first.", MessageType.Warning);
                return;
            }

            // Header with refresh
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Test Players", _headerStyle);
            GUILayout.FlexibleSpace();

            EditorGUI.BeginDisabledGroup(_isLoadingTestPlayers);
            if (GUILayout.Button(_isLoadingTestPlayers ? "Loading..." : "Refresh", GUILayout.Width(80)))
            {
                FetchTestPlayersAsync();
            }
            EditorGUI.EndDisabledGroup();

            if (GUILayout.Button("+ New", GUILayout.Width(60)))
            {
                Application.OpenURL(GetDashboardUrl() + "/lore/playground");
            }
            EditorGUILayout.EndHorizontal();

            // Error display
            if (!string.IsNullOrEmpty(_testPlayersLoadError))
            {
                EditorGUILayout.HelpBox(_testPlayersLoadError, MessageType.Error);
            }

            EditorGUILayout.Space(8);

            // Active player selection info
            DrawActivePlayerSelector();

            EditorGUILayout.Space(16);

            if (_cachedTestPlayers.Count == 0)
            {
                if (_isLoadingTestPlayers)
                {
                    EditorGUILayout.HelpBox("Loading test players...", MessageType.Info);
                }
                else
                {
                    EditorGUILayout.HelpBox(
                        "No test players found.\n\nCreate test players in the LoreMind dashboard, then click Refresh.",
                        MessageType.Info);
                }
                return;
            }

            EditorGUILayout.LabelField($"{_cachedTestPlayers.Count} Test Players", EditorStyles.miniLabel);

            // Split view: list + preview
            EditorGUILayout.BeginHorizontal();

            // List (35%)
            EditorGUILayout.BeginVertical(GUILayout.Width(position.width * 0.35f));
            _testPlayersScrollPosition = EditorGUILayout.BeginScrollView(_testPlayersScrollPosition, GUILayout.Height(300));

            for (int i = 0; i < _cachedTestPlayers.Count; i++)
            {
                var player = _cachedTestPlayers[i];
                bool isSelected = i == _selectedTestPlayerIndex;

                var style = isSelected ? _selectedListItemStyle : _listItemStyle;
                EditorGUILayout.BeginHorizontal(style);

                if (GUILayout.Button(new GUIContent(player.name, $"Player ID: {player.playerId}"), EditorStyles.label))
                {
                    _selectedTestPlayerIndex = i;
                    FetchSelectedPlayerMemoriesAsync();
                }

                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();

            GUILayout.Space(8);

            // Preview (65%)
            EditorGUILayout.BeginVertical();
            DrawTestPlayerPreview();
            EditorGUILayout.EndVertical();

            EditorGUILayout.EndHorizontal();
        }

        private void DrawActivePlayerSelector()
        {
            var settings = LoreMindProjectSettings.Instance;

            EditorGUILayout.BeginVertical(_sectionBoxStyle);
            EditorGUILayout.LabelField("Active Test Player", EditorStyles.boldLabel);

            if (_cachedTestPlayers.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    "No test players available. Create one in the LoreMind dashboard, then click Refresh.",
                    MessageType.Info);
                EditorGUILayout.EndVertical();
                return;
            }

            // Build dropdown options from test players only
            var options = _cachedTestPlayers.Select(p => $"{p.name} ({p.playerId})").ToArray();

            // Find current selection
            int currentIndex = 0;
            if (!string.IsNullOrEmpty(settings.SelectedTestPlayerDbId))
            {
                var index = _cachedTestPlayers.FindIndex(p => p.id == settings.SelectedTestPlayerDbId);
                if (index >= 0)
                {
                    currentIndex = index;
                }
            }

            EditorGUI.BeginChangeCheck();
            int newIndex = EditorGUILayout.Popup("Select", currentIndex, options);
            if (EditorGUI.EndChangeCheck())
            {
                var selectedPlayer = _cachedTestPlayers[newIndex];
                settings.UseCustomPlayerId = false;
                settings.SelectedTestPlayerDbId = selectedPlayer.id;
                settings.TestPlayerId = selectedPlayer.playerId;
            }

            // Show current effective player ID
            EditorGUILayout.LabelField($"Active ID: {settings.TestPlayerId}", EditorStyles.miniLabel);

            EditorGUILayout.EndVertical();
        }

        private void DrawTestPlayerPreview()
        {
            if (_selectedTestPlayerIndex < 0 || _selectedTestPlayerIndex >= _cachedTestPlayers.Count)
            {
                EditorGUILayout.HelpBox("Select a test player to view details", MessageType.Info);
                return;
            }

            var player = _cachedTestPlayers[_selectedTestPlayerIndex];
            var settings = LoreMindProjectSettings.Instance;

            // Name
            EditorGUILayout.LabelField(player.name, _previewNameStyle);

            // Info lines
            EditorGUILayout.LabelField($"Player ID: {player.playerId}", EditorStyles.miniLabel);
            EditorGUILayout.LabelField($"Memories: {player.memoryCount}", EditorStyles.miniLabel);

            if (!string.IsNullOrEmpty(player.createdAt))
            {
                EditorGUILayout.LabelField($"Created: {FormatDateTime(player.createdAt)}", EditorStyles.miniLabel);
            }

            GUILayout.Space(16);

            // Actions — compact, left-aligned
            EditorGUILayout.BeginHorizontal();

            // Set as active button
            bool isActive = !settings.UseCustomPlayerId && settings.SelectedTestPlayerDbId == player.id;
            EditorGUI.BeginDisabledGroup(isActive);
            if (GUILayout.Button(isActive ? "Active" : "Set Active", GUILayout.Width(90)))
            {
                settings.UseCustomPlayerId = false;
                settings.SelectedTestPlayerDbId = player.id;
                settings.TestPlayerId = player.playerId;
                Repaint();
            }
            EditorGUI.EndDisabledGroup();

            // Delete button — destructive style with red text
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            GUILayout.Space(16);

            // Memories section
            EditorGUILayout.LabelField("Memories", _fieldLabelStyle);

            if (_isLoadingMemories)
            {
                EditorGUILayout.LabelField("Loading...", EditorStyles.miniLabel);
            }
            else if (!string.IsNullOrEmpty(_memoryLoadError))
            {
                EditorGUILayout.HelpBox(_memoryLoadError, MessageType.Error);
            }
            else if (_selectedPlayerMemories != null && _selectedPlayerMemories.Length > 0)
            {
                // Count unique NPCs (mindIds)
                int npcCount = _selectedPlayerMemories.Select(m => m.mindId).Distinct().Count();
                string npcText = npcCount == 1 ? "1 NPC" : $"{npcCount} NPCs";
                EditorGUILayout.LabelField($"{_selectedPlayerMemories.Length} memories across {npcText}", EditorStyles.miniLabel);

                GUILayout.Space(8);

                // Clear memories button
                EditorGUILayout.BeginHorizontal();
                var prevBgColor = GUI.backgroundColor;
                GUI.backgroundColor = _warningColor;
                if (GUILayout.Button($"Clear All {_selectedPlayerMemories.Length} Memories", GUILayout.Width(220)))
                {
                    if (EditorUtility.DisplayDialog("Clear Memories",
                        $"Clear all {_selectedPlayerMemories.Length} memories for '{player.name}'?\n\nThis cannot be undone.",
                        "Clear", "Cancel"))
                    {
                        ClearTestPlayerMemoriesAsync(player.id);
                    }
                }
                GUI.backgroundColor = prevBgColor;
                GUILayout.FlexibleSpace();
                EditorGUILayout.EndHorizontal();
            }
            else
            {
                EditorGUILayout.LabelField("No memories stored", EditorStyles.miniLabel);
            }
        }

        #endregion

        #region NPCs Tab

        private void DrawNPCsTab()
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("NPCs in Scene", _headerStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Refresh", GUILayout.Width(80)))
            {
                RefreshNPCCache();
            }
            EditorGUILayout.EndHorizontal();

            if (_cachedNPCs == null || _cachedNPCs.Length == 0)
            {
                EditorGUILayout.HelpBox("No LoreMindNPC components found in the current scene.\n\nAdd NPCs using: Tools > LoreMind > Add NPC to Scene", MessageType.Info);

                if (GUILayout.Button("Add NPC to Scene", GUILayout.Height(30)))
                {
                    AddNPCToScene();
                }
                return;
            }

            EditorGUILayout.LabelField($"Found {_cachedNPCs.Length} LoreMindNPC components", EditorStyles.miniLabel);
            EditorGUILayout.Space(8);

            _npcListScrollPosition = EditorGUILayout.BeginScrollView(_npcListScrollPosition);

            foreach (var npc in _cachedNPCs)
            {
                if (npc == null) continue;

                EditorGUILayout.BeginVertical(_listItemStyle);

                // NPC name and status
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(npc.gameObject.name, EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();

                // Entity Mind status
                var mind = !string.IsNullOrEmpty(npc.EntityMindId) ? EntityMindCache.GetById(npc.EntityMindId) : null;
                if (mind != null)
                {
                    EditorGUILayout.LabelField(mind.entityName, EditorStyles.miniLabel, GUILayout.Width(100));
                }
                else if (string.IsNullOrEmpty(npc.EntityMindId))
                {
                    var prevColor = GUI.color;
                    GUI.color = _errorColor;
                    EditorGUILayout.LabelField(
                        new GUIContent("No Entity Mind", "Select an Entity Mind in the Inspector to give this NPC a personality."),
                        EditorStyles.miniLabel, GUILayout.Width(100));
                    GUI.color = prevColor;
                }
                else
                {
                    var prevColor = GUI.color;
                    GUI.color = _warningColor;
                    EditorGUILayout.LabelField(
                        new GUIContent("Not synced", "Entity Mind ID is set but not found locally. Click Refresh Entity Minds."),
                        EditorStyles.miniLabel, GUILayout.Width(100));
                    GUI.color = prevColor;
                }

                EditorGUILayout.EndHorizontal();

                // Actions
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Select", GUILayout.Width(60)))
                {
                    Selection.activeGameObject = npc.gameObject;
                    EditorGUIUtility.PingObject(npc.gameObject);
                }
                if (GUILayout.Button("Configure", GUILayout.Width(80)))
                {
                    Selection.activeGameObject = npc.gameObject;
                }

                // Test button (play mode only)
                EditorGUI.BeginDisabledGroup(!Application.isPlaying || string.IsNullOrEmpty(npc.EntityMindId));
                if (GUILayout.Button("Test", GUILayout.Width(50)))
                {
                    npc.Respond(_testInput);
                }
                EditorGUI.EndDisabledGroup();

                EditorGUILayout.EndHorizontal();

                // Runtime status
                if (Application.isPlaying)
                {
                    if (npc.IsProcessing)
                    {
                        EditorGUILayout.LabelField("Processing...", EditorStyles.miniLabel);
                    }
                    else if (!string.IsNullOrEmpty(npc.LastResponse))
                    {
                        EditorGUILayout.LabelField($"Last: {TruncateString(npc.LastResponse, 50)}", EditorStyles.miniLabel);
                    }
                }

                EditorGUILayout.EndVertical();
            }

            EditorGUILayout.EndScrollView();

            // Test input (play mode)
            if (Application.isPlaying)
            {
                EditorGUILayout.Space(16);
                EditorGUILayout.LabelField("Test Input", EditorStyles.boldLabel);
                _testInput = EditorGUILayout.TextField(_testInput);
            }
        }

        #endregion

        #region Voice Tab

        private void DrawVoiceTab()
        {
            var settings = LoreMindProjectSettings.Instance;

            // Info box
            EditorGUILayout.BeginVertical(_statusBoxStyle);
            EditorGUILayout.LabelField("Voice Input is Optional", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Voice input allows players to speak to NPCs using their microphone. " +
                "Most developers use text-based dialogue systems instead.\n\n" +
                "Enable voice input only if your game requires it.",
                MessageType.Info);
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(16);

            // STT Toggle
            EditorGUILayout.LabelField("Speech-to-Text Configuration", _headerStyle);
            EditorGUILayout.BeginVertical(_sectionBoxStyle);

            EditorGUI.BeginChangeCheck();
            bool enableSTT = EditorGUILayout.Toggle(
                new GUIContent("Enable Voice Input", "Enables speech-to-text for voice input"),
                settings.enableSTT);

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(settings, "Toggle STT");
                settings.enableSTT = enableSTT;
                if (enableSTT && settings.sttProvider == STTProviderType.None)
                {
                    settings.sttProvider = STTProviderType.Whisper;
                }
                settings.Save();
            }

            if (settings.enableSTT)
            {
                EditorGUILayout.Space(4);

                // Provider
                EditorGUI.BeginChangeCheck();
                var provider = (STTProviderType)EditorGUILayout.EnumPopup("Provider", settings.sttProvider);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(settings, "Change STT Provider");
                    settings.sttProvider = provider;
                    settings.Save();
                }

                // Whisper check
                #if !LOREMIND_WHISPER
                EditorGUILayout.Space(4);
                EditorGUILayout.HelpBox(
                    "whisper.unity package not detected.\n\n" +
                    "Install via Package Manager:\n" +
                    "1. Open Window > Package Manager\n" +
                    "2. Click + > Add package from git URL\n" +
                    "3. Paste the URL below and click Add\n\n" +
                    "The LOREMIND_WHISPER define will be added automatically.",
                    MessageType.Warning);

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Copy Git URL to Clipboard"))
                {
                    GUIUtility.systemCopyBuffer = LoreMindPackages.WhisperUnityGitUrl;
                    Debug.Log("[LoreMind] whisper.unity git URL copied to clipboard.");
                }
                if (GUILayout.Button("View on GitHub"))
                {
                    Application.OpenURL(LoreMindPackages.WhisperUnityRepositoryUrl);
                }
                EditorGUILayout.EndHorizontal();
                #else
                DrawWhisperModelDownloader();
                #endif

                EditorGUILayout.Space(4);

                // Language
                EditorGUI.BeginChangeCheck();
                string language = EditorGUILayout.TextField(new GUIContent("Language Code", "For example en, de; auto detects it. Leave empty to keep the WhisperManager's own language."), settings.whisperLanguage);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(settings, "Change Whisper Language");
                    settings.whisperLanguage = language;
                    settings.Save();
                }
            }

            EditorGUILayout.EndVertical();

            // Microphone settings (only when STT enabled)
            if (settings.enableSTT)
            {
                EditorGUILayout.Space(16);
                EditorGUILayout.LabelField("Microphone Settings", _headerStyle);
                EditorGUILayout.BeginVertical(_sectionBoxStyle);

                // Device selection
                string[] devices = Microphone.devices;
                if (devices.Length == 0)
                {
                    EditorGUILayout.HelpBox("No microphone devices found", MessageType.Warning);
                }
                else
                {
                    string currentDevice = string.IsNullOrEmpty(settings.defaultMicrophoneDevice)
                        ? "(System Default)"
                        : settings.defaultMicrophoneDevice;

                    EditorGUILayout.LabelField("Current Device", currentDevice);

                    if (GUILayout.Button("Select Microphone"))
                    {
                        var menu = new GenericMenu();
                        menu.AddItem(new GUIContent("(System Default)"), string.IsNullOrEmpty(settings.defaultMicrophoneDevice), () =>
                        {
                            Undo.RecordObject(settings, "Change Microphone");
                            settings.defaultMicrophoneDevice = "";
                            settings.Save();
                        });

                        foreach (var device in devices)
                        {
                            string d = device;
                            menu.AddItem(new GUIContent(device), settings.defaultMicrophoneDevice == device, () =>
                            {
                                Undo.RecordObject(settings, "Change Microphone");
                                settings.defaultMicrophoneDevice = d;
                                settings.Save();
                            });
                        }

                        menu.ShowAsContext();
                    }
                }

                EditorGUILayout.EndVertical();
            }

            // Scene Setup
            EditorGUILayout.Space(16);
            EditorGUILayout.LabelField("Scene Setup", _headerStyle);
            EditorGUILayout.BeginVertical(_sectionBoxStyle);

            EditorGUILayout.HelpBox(
                "Voice input requires two components in your scene:\n" +
                "1. WhisperManager — loads the AI model and runs transcription\n" +
                "2. Player Voice Input — captures microphone audio and sends text to NPCs",
                MessageType.Info);

#if LOREMIND_WHISPER
            // WhisperManager check
            var whisperManager = UnityEngine.Object.FindFirstObjectByType<WhisperManager>();
            EditorGUILayout.BeginHorizontal();
            DrawSceneCheckIcon(whisperManager != null);
            EditorGUILayout.LabelField(whisperManager != null
                ? "WhisperManager found in scene"
                : "WhisperManager not in scene");
            if (whisperManager == null)
            {
                if (GUILayout.Button("Add", GUILayout.Width(60)))
                {
                    AddWhisperManagerToScene();
                }
            }
            EditorGUILayout.EndHorizontal();

            // Voice Input check
            var voiceInput = UnityEngine.Object.FindFirstObjectByType<LoreMindVoiceInput>();
            EditorGUILayout.BeginHorizontal();
            DrawSceneCheckIcon(voiceInput != null);
            EditorGUILayout.LabelField(voiceInput != null
                ? "Player Voice Input found in scene"
                : "Player Voice Input not in scene");
            if (voiceInput == null)
            {
                if (GUILayout.Button("Add", GUILayout.Width(60)))
                {
                    AddPlayerVoiceInputToScene();
                }
            }
            EditorGUILayout.EndHorizontal();
#else
            if (GUILayout.Button("Add Player Voice Input to Scene", GUILayout.Height(30)))
            {
                AddPlayerVoiceInputToScene();
            }
#endif

            EditorGUILayout.EndVertical();
        }

        #region Model Download System

        /// <summary>
        /// Holds state for a model download operation.
        /// </summary>
        private class ModelDownloadState
        {
            public bool isDownloading;
            public bool isVerifying;
            public float progress;
            public string error;
            public int selectedIndex;
            public UnityWebRequest activeRequest;
            public WhisperModelCatalog.Model activeModel;
            public string tempPath;
            public string destPath;
            public Task<string> verifyTask;

            public void Reset()
            {
                isDownloading = false;
                isVerifying = false;
                progress = 0f;
                error = null;
                activeModel = null;
                verifyTask = null;
            }

            public void Cancel(string logName)
            {
                if (activeRequest != null)
                {
                    activeRequest.Abort();
                    activeRequest.Dispose();
                    activeRequest = null;
                }
                DeleteTempFile();
                Reset();
                LoreMindLogger.LogDebug(LogCategory.Editor, $"{logName} download cancelled.");
            }

            public void DeleteTempFile()
            {
                if (!string.IsNullOrEmpty(tempPath) && File.Exists(tempPath))
                {
                    try { File.Delete(tempPath); }
                    catch (IOException) { /* a locked temp file is removed with the Temp folder */ }
                }
                tempPath = null;
            }
        }

        // Shared download states
        private static readonly ModelDownloadState _whisperState = new ModelDownloadState { selectedIndex = 1 }; // Default to base

        /// <summary>
        /// Draws a unified model download UI with progress, cancel, and error handling.
        /// </summary>
        private void DrawModelDownloader(
            string label,
            string destDir,
            WhisperModelCatalog.Model[] models,
            ModelDownloadState state,
            string manualDownloadUrl,
            Action<int> onDownload)
        {
            // Check which models are installed
            var installedModels = new List<string>();
            foreach (var model in models)
            {
                if (File.Exists(Path.Combine(destDir, model.File)))
                    installedModels.Add(model.Name);
            }

            EditorGUILayout.LabelField(label, EditorStyles.boldLabel);

            // Show installed status
            if (installedModels.Count > 0)
            {
                EditorGUILayout.BeginHorizontal();
                var prevColor = GUI.color;
                GUI.color = _connectedColor;
                GUILayout.Label("✓", GUILayout.Width(20));
                GUI.color = prevColor;
                EditorGUILayout.LabelField($"Installed: {string.Join(", ", installedModels)}", EditorStyles.label);
                EditorGUILayout.EndHorizontal();
            }

            // Download UI
            if (state.isVerifying)
            {
                EditorGUI.ProgressBar(
                    EditorGUILayout.GetControlRect(GUILayout.Height(20)),
                    1f,
                    $"Verifying {state.activeModel?.Name} (SHA-256)...");
            }
            else if (state.isDownloading)
            {
                // Progress bar with cancel button
                EditorGUILayout.BeginHorizontal();
                EditorGUI.ProgressBar(
                    EditorGUILayout.GetControlRect(GUILayout.Height(20)),
                    state.progress,
                    $"Downloading {models[state.selectedIndex].Name}... {(state.progress * 100):F0}%");
                if (GUILayout.Button("Cancel", GUILayout.Width(60), GUILayout.Height(20)))
                {
                    state.Cancel(label);
                }
                EditorGUILayout.EndHorizontal();
            }
            else
            {
                // Model selection dropdown
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField("Download:", GUILayout.Width(65));
                state.selectedIndex = EditorGUILayout.Popup(state.selectedIndex,
                    models.Select(m => $"{m.Name} ({m.Size / 1_000_000} MB)").ToArray());
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.LabelField(models[state.selectedIndex].Description, EditorStyles.miniLabel);

                if (GUILayout.Button("Download Model", GUILayout.Height(24)))
                {
                    onDownload(state.selectedIndex);
                }
            }

            // Error display with manual download fallback
            if (!string.IsNullOrEmpty(state.error))
            {
                EditorGUILayout.HelpBox(state.error, MessageType.Error);

                EditorGUILayout.LabelField("Manual Download:", EditorStyles.boldLabel);
                EditorGUILayout.SelectableLabel(manualDownloadUrl, EditorStyles.miniLabel, GUILayout.Height(16));
                EditorGUILayout.LabelField($"Place files in: {destDir}", EditorStyles.miniLabel);
            }

            // Open folder button
            if (GUILayout.Button($"Open {Path.GetFileName(destDir)} Folder"))
            {
                if (!Directory.Exists(destDir))
                    Directory.CreateDirectory(destDir);
                EditorUtility.RevealInFinder(destDir);
            }
        }

        /// <summary>
        /// Starts a model download using UnityWebRequest. The file is written to the
        /// project's Temp folder and moved into place only after its size and SHA-256
        /// match (see UpdateDownloadState).
        /// </summary>
        private static void StartModelDownload(WhisperModelCatalog.Model model, string destDir, ModelDownloadState state)
        {
            if (!Directory.Exists(destDir))
                Directory.CreateDirectory(destDir);

            state.activeRequest?.Dispose();
            state.DeleteTempFile();

            // https://docs.unity3d.com/ScriptReference/FileUtil.GetUniqueTempPathInProject.html
            state.tempPath = FileUtil.GetUniqueTempPathInProject();
            state.destPath = Path.Combine(destDir, model.File);
            state.activeModel = model;

            var request = new UnityWebRequest(model.Url, UnityWebRequest.kHttpVerbGET);
            request.downloadHandler = new DownloadHandlerFile(state.tempPath) { removeFileOnAbort = true };
            request.SetRequestHeader("User-Agent", "Unity/LoreMind (https://loremind.peekgames.dev)");
            request.SendWebRequest();

            state.activeRequest = request;
            state.isDownloading = true;
            state.isVerifying = false;
            state.progress = 0f;
            state.error = null;

            EditorApplication.update -= UpdateAllDownloads;
            EditorApplication.update += UpdateAllDownloads;
        }

        /// <summary>
        /// Polls all active downloads and updates progress.
        /// </summary>
        private static void UpdateAllDownloads()
        {
            bool anyActive = false;

            // Update Whisper
            anyActive |= UpdateDownloadState(_whisperState, "Whisper model", WhisperModelCatalog.ManualDownloadUrl);

            if (!anyActive)
            {
                EditorApplication.update -= UpdateAllDownloads;
            }
        }

        /// <summary>
        /// Moves a verified download to <paramref name="destPath"/>. An existing file is
        /// swapped in one step with File.Replace (never delete-then-move, which can leave
        /// no model if the move fails), so the old model stays until the new one is in
        /// place. Returns null on success, otherwise why it failed (the temp file is left
        /// for the caller to delete).
        /// https://learn.microsoft.com/dotnet/api/system.io.file.replace
        /// </summary>
        internal static string MoveVerifiedFile(string tempPath, string destPath)
        {
            try
            {
                string directory = Path.GetDirectoryName(destPath);
                if (!string.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);

                if (File.Exists(destPath))
                    File.Replace(tempPath, destPath, null);
                else
                    File.Move(tempPath, destPath);
                return null;
            }
            catch (IOException ex)
            {
                return $"could not move the model into place: {ex.Message}";
            }
            catch (UnauthorizedAccessException ex)
            {
                return $"could not move the model into place: {ex.Message}";
            }
        }

        /// <summary>
        /// Updates a single download state. Returns true while a download or its
        /// verification is in progress.
        /// </summary>
        private static bool UpdateDownloadState(ModelDownloadState state, string logName, string manualUrl)
        {
            if (state.isVerifying)
            {
                if (state.verifyTask == null || !state.verifyTask.IsCompleted)
                    return true;

                string problem = state.verifyTask.IsFaulted
                    ? state.verifyTask.Exception?.GetBaseException().Message
                    : state.verifyTask.Result;

                if (problem == null)
                {
                    problem = MoveVerifiedFile(state.tempPath, state.destPath);
                    if (problem == null)
                    {
                        state.tempPath = null;
                        LoreMindLogger.LogDebug(LogCategory.Editor, $"{logName} downloaded and verified.");
                        AssetDatabase.Refresh();
                    }
                }

                state.DeleteTempFile();
                state.isVerifying = false;
                state.isDownloading = false;
                state.verifyTask = null;
                state.progress = 0f;

                if (problem != null)
                {
                    state.error = $"The downloaded {state.activeModel?.File} was rejected and deleted: {problem}\n\nManual: {manualUrl}";
                    LoreMindLogger.LogError(LogCategory.Editor, $"{logName} verification failed: {problem}");
                }

                state.activeModel = null;
                return false;
            }

            if (state.activeRequest == null)
                return false;

            state.progress = state.activeRequest.downloadProgress;

            if (state.activeRequest.isDone)
            {
                bool success = state.activeRequest.result == UnityWebRequest.Result.Success;
                string requestError = state.activeRequest.error;
                state.activeRequest.Dispose();
                state.activeRequest = null;

                if (success)
                {
                    // Hash off the main thread: models are up to ~490 MB
                    var model = state.activeModel;
                    string tempPath = state.tempPath;
                    state.verifyTask = Task.Run(() => WhisperModelCatalog.Verify(tempPath, model.Size, model.Sha256));
                    state.isVerifying = true;
                    return true;
                }

                state.DeleteTempFile();
                state.error = $"Download failed: {requestError}\n\nManual: {manualUrl}";
                LoreMindLogger.LogError(LogCategory.Editor, $"{logName} download failed: {requestError}");
                state.isDownloading = false;
                state.progress = 0f;
                state.activeModel = null;
            }

            return true;
        }

        #endregion

        private void DrawWhisperModelDownloader()
        {
            string whisperDir = Path.Combine(Application.streamingAssetsPath, "Whisper");
            EditorGUILayout.Space(8);
            DrawModelDownloader(
                "Whisper Models",
                whisperDir,
                WhisperModelCatalog.Models,
                _whisperState,
                WhisperModelCatalog.ManualDownloadUrl,
                (index) => StartModelDownload(WhisperModelCatalog.Models[index], whisperDir, _whisperState));
        }

        #endregion

        #region Settings Tab

        private void DrawSettingsTab()
        {
            var settings = LoreMindProjectSettings.Instance;

            // API Settings
            EditorGUILayout.LabelField("API Configuration", _headerStyle);
            EditorGUILayout.BeginVertical(_sectionBoxStyle);

            EditorGUI.BeginChangeCheck();
            string baseUrl = EditorGUILayout.TextField(
                new GUIContent("Base URL", "Leave empty for production"),
                settings.cloudBaseUrl);

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(settings, "Change API URL");
                settings.cloudBaseUrl = baseUrl;
                settings.Save();
                InvalidateEditorApiClient();
            }

            EditorGUILayout.HelpBox(
                "Leave empty for production: https://loremind.peekgames.dev/api/loremind/v1",
                MessageType.None);

            if (!string.IsNullOrWhiteSpace(settings.cloudBaseUrl))
            {
                string problem = LoreMindUrlPolicy.Validate(settings.cloudBaseUrl, allowLoopbackHttp: true);
                string otherHost = LoreMindUrlPolicy.NonOfficialHost(settings.cloudBaseUrl);
                if (problem != null)
                {
                    // Matches GetBaseUrl(), which every Editor tool and the EditorDirect transport use
                    EditorGUILayout.HelpBox(
                        $"This URL is ignored: {problem} The Editor tools and EditorDirect requests go to " +
                        $"production ({LoreMindUrlPolicy.ProductionApiBaseUrl}) instead.",
                        MessageType.Error);
                }
                else if (otherHost != null)
                {
                    EditorGUILayout.HelpBox(
                        $"Your API keys will be sent to {otherHost}, which is not a LoreMind server. " +
                        "Only use a host you control.",
                        MessageType.Warning);
                }
            }

            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(16);

            // Debug Settings
            EditorGUILayout.LabelField("Debug & Logging", _headerStyle);
            EditorGUILayout.BeginVertical(_sectionBoxStyle);

            EditorGUI.BeginChangeCheck();

            var logLevel = (LogLevel)EditorGUILayout.EnumPopup("Log Level", settings.defaultLogLevel);
            bool showGizmos = EditorGUILayout.Toggle("Show Scene Gizmos", settings.showGizmosByDefault);
            bool showDebugGUI = EditorGUILayout.Toggle("Show Debug GUI (Runtime)", settings.showDebugGUIByDefault);

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(settings, "Change Debug Settings");
                settings.defaultLogLevel = logLevel;
                settings.showGizmosByDefault = showGizmos;
                settings.showDebugGUIByDefault = showDebugGUI;
                settings.Save();
            }

            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(16);

            DrawUpdatesSection();

            EditorGUILayout.Space(16);

            // Actions
            EditorGUILayout.LabelField("Actions", _headerStyle);
            EditorGUILayout.BeginVertical(_sectionBoxStyle);

            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button("Ping Settings Asset"))
            {
                EditorGUIUtility.PingObject(settings);
                Selection.activeObject = settings;
            }

            if (GUILayout.Button(new GUIContent("Run Upgrade Check",
                    "Checks this project after a LoreMind update: fixes what it safely can and lists what to look at.")))
            {
                LoreMindUpgradeCheckWindow.RunAndShow();
            }

            if (GUILayout.Button("Reset to Defaults"))
            {
                if (EditorUtility.DisplayDialog("Reset Settings",
                    "Reset all settings to defaults?",
                    "Reset", "Cancel"))
                {
                    Undo.RecordObject(settings, "Reset Settings");
                    settings.ResetToFactoryDefaults();
                }
            }

            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();

        }

        /// <summary>The latest check this session, or the last one saved for this project.</summary>
        private LoreMindUpdateCheck.Result CurrentUpdateResult() =>
            _updateCheckResult ?? LoreMindUpdateCheck.CachedResult();

        private void DrawUpdateBanner()
        {
            var result = CurrentUpdateResult();
            string notice = LoreMindUpdateCheck.Notice(result);
            if (notice == null)
                return;

            EditorGUILayout.Space(4);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(8);
            EditorGUILayout.HelpBox(notice, MessageType.Info);
            if (GUILayout.Button("Release Notes", GUILayout.Width(110), GUILayout.Height(38)))
                Application.OpenURL(result.ReleaseNotesUrl);
            if (GUILayout.Button("How to Update", GUILayout.Width(110), GUILayout.Height(38)))
            {
                _currentTab = Tab.Settings;
                _scrollPosition = Vector2.zero;
            }
            GUILayout.Space(4);
            EditorGUILayout.EndHorizontal();
        }

        private void DrawUpdatesSection()
        {
            var package = LoreMindUpdateCheck.FindInstalledPackage();
            string installed = package != null ? package.version : LoreMindVersion.Current;

            EditorGUILayout.LabelField("Updates", _headerStyle);
            EditorGUILayout.BeginVertical(_sectionBoxStyle);

            EditorGUILayout.LabelField("Installed",
                $"{installed} ({LoreMindUpdateCheck.DescribeInstall(package)})");

            var result = CurrentUpdateResult();
            if (result != null)
            {
                if (!result.Succeeded)
                {
                    EditorGUILayout.HelpBox($"Could not check for updates: {result.Error}", MessageType.Warning);
                }
                else
                {
                    EditorGUILayout.LabelField("Latest", result.LatestVersion);
                    if (!result.UpdateAvailable)
                    {
                        EditorGUILayout.HelpBox("LoreMind is up to date.", MessageType.Info);
                    }
                    else
                    {
                        EditorGUILayout.HelpBox(
                            LoreMindUpdateCheck.Notice(result) + "\n\n" + LoreMindUpdateCheck.InstructionsForThisProject(result),
                            MessageType.Info);
                    }
                }
            }

            EditorGUILayout.BeginHorizontal();

            using (new EditorGUI.DisabledScope(_isCheckingForUpdates))
            {
                if (GUILayout.Button(_isCheckingForUpdates ? "Checking..." : "Check for Updates"))
                    CheckForUpdatesAsync();
            }

            if (result != null && result.Succeeded && result.UpdateAvailable)
            {
                if (GUILayout.Button("Open Package Manager"))
                    LoreMindUpdateCheck.OpenPackageManager();
                if (GUILayout.Button("Copy Git URL"))
                    GUIUtility.systemCopyBuffer = LoreMindUpdateCheck.GitUrlForThisProject(result);
            }

            if (GUILayout.Button("Release Notes"))
            {
                Application.OpenURL(result != null && result.Succeeded
                    ? result.ReleaseNotesUrl
                    : LoreMindUpdateCheck.ReleasesUrl);
            }

            EditorGUILayout.EndHorizontal();

            EditorGUI.BeginChangeCheck();
            bool daily = EditorGUILayout.Toggle(
                new GUIContent("Check Once a Day",
                    "Looks for a new LoreMind version once a day. When there is one, this window shows it and the Console has a message."),
                LoreMindUpdateCheck.DailyCheckEnabled);
            if (EditorGUI.EndChangeCheck())
                LoreMindUpdateCheck.DailyCheckEnabled = daily;

            EditorGUILayout.EndVertical();
        }

        private async void CheckForUpdatesAsync()
        {
            _isCheckingForUpdates = true;
            Repaint();
            try
            {
                _updateCheckResult = await LoreMindUpdateCheck.CheckAsync(_windowCancellation.Token);
            }
            finally
            {
                _isCheckingForUpdates = false;
                Repaint();
            }
        }

        #endregion

        #region API Methods

        private void EnsureEditorApiClient()
        {
            // One shared factory: validated base URL (GetBaseUrl), never a raw override
            if (_editorApiClient == null)
                _editorApiClient = LoreMindEditorClients.CreateEditorApiClient(LoreMindProjectSettings.Instance);
        }

        private void InvalidateEditorApiClient()
        {
            _editorApiClient = null;
        }

        #region Lore Sync

        private void DrawLoreSyncSection()
        {
            var settings = LoreMindProjectSettings.Instance;

            EditorGUILayout.LabelField("Lore Sync", _headerStyle);
            EditorGUILayout.BeginVertical(_sectionBoxStyle);

            EditorGUILayout.LabelField(
                "Sync lore data from LoreMind to local .loremind/ files for narrative designers and AI-assisted development tools.",
                EditorStyles.wordWrappedLabel);

            EditorGUILayout.Space(4);

            // Last sync timestamp
            var lastSync = LoreMindSync.GetLastSyncTime();
            if (lastSync.HasValue)
            {
                EditorGUILayout.LabelField("Last synced:", lastSync.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"));
            }
            else
            {
                EditorGUILayout.LabelField("Last synced:", "Never");
            }

            EditorGUILayout.Space(4);

            // Sync button
            EditorGUI.BeginDisabledGroup(_isSyncingLore || !settings.IsEditorConfigured);
            if (GUILayout.Button(_isSyncingLore ? "Syncing..." : "Sync Lore Data", GUILayout.Height(28)))
            {
                StartLoreSync();
            }
            EditorGUI.EndDisabledGroup();

            // Progress
            if (_isSyncingLore && !string.IsNullOrEmpty(_syncLoreProgress))
            {
                EditorGUILayout.HelpBox(_syncLoreProgress, MessageType.Info);
            }

            // Error
            if (!string.IsNullOrEmpty(_syncLoreError))
            {
                EditorGUILayout.HelpBox($"Sync failed: {_syncLoreError}", MessageType.Error);
            }

            // Last sync result summary
            if (_lastSyncResult != null && _lastSyncResult.success)
            {
                EditorGUILayout.HelpBox(
                    $"Synced: {_lastSyncResult.mindCount} minds, {_lastSyncResult.documentCount} documents, " +
                    $"{_lastSyncResult.tagCount} tags, {_lastSyncResult.locationCount} locations, " +
                    $"{_lastSyncResult.relationshipCount} relationships, {_lastSyncResult.relationshipTypeCount} custom types",
                    MessageType.Info);
            }

            if (!settings.IsEditorConfigured)
            {
                EditorGUILayout.HelpBox(
                    "Configure your Editor API Key above to enable lore sync.",
                    MessageType.Warning);
            }

            EditorGUILayout.EndVertical();
        }

        private async void StartLoreSync()
        {
            var settings = LoreMindProjectSettings.Instance;
            if (settings == null || !settings.IsEditorConfigured)
            {
                _syncLoreError = "Please configure your Editor API Key first.";
                return;
            }

            _isSyncingLore = true;
            _syncLoreError = null;
            _syncLoreProgress = "Starting sync...";
            _lastSyncResult = null;
            Repaint();

            try
            {
                EnsureEditorApiClient();
                if (_editorApiClient == null)
                {
                    _syncLoreError = "Failed to create API client. Check your API key.";
                    return;
                }

                var result = await LoreMindSync.SyncAsync(_editorApiClient, (message, progress) =>
                {
                    _syncLoreProgress = message;
                    Repaint();
                });

                _lastSyncResult = result;

                if (!result.success)
                {
                    _syncLoreError = result.error;
                }
                else
                {
                    _syncLoreError = null;
                    Debug.Log($"[LoreMind] Lore sync complete: {result.mindCount} minds, {result.documentCount} documents, " +
                              $"{result.tagCount} tags, {result.locationCount} locations, {result.relationshipCount} relationships");
                }
            }
            catch (Exception ex)
            {
                _syncLoreError = ex.Message;
            }
            finally
            {
                _isSyncingLore = false;
                _syncLoreProgress = null;
                Repaint();
            }
        }

        #endregion

        private async void FetchEntityMindsAsync()
        {
            var settings = LoreMindProjectSettings.Instance;
            if (settings == null || !settings.IsEditorConfigured)
            {
                _entityMindsLoadError = "Please configure your Editor API Key";
                return;
            }

            _isLoadingEntityMinds = true;
            _entityMindsLoadError = null;
            Repaint();

            try
            {
                EnsureEditorApiClient();

                if (_editorApiClient == null)
                {
                    _entityMindsLoadError = "Failed to create API client. Check your configuration.";
                    return;
                }

                var minds = await _editorApiClient.FetchEntityMindsAsync();

                EntityMindCache.UpdateCache(minds);
                _entityMindsLoadError = null;
                _selectedEntityMindIndex = minds.Length > 0 ? 0 : -1;
            }
            catch (Exception ex)
            {
                _entityMindsLoadError = ex.Message;
            }
            finally
            {
                _isLoadingEntityMinds = false;
                Repaint();
            }
        }

        #endregion

        #region Test Player API Methods

        private async void FetchTestPlayersAsync()
        {
            var settings = LoreMindProjectSettings.Instance;
            if (settings == null || !settings.IsEditorConfigured)
            {
                _testPlayersLoadError = "Please configure your Editor API Key";
                return;
            }

            _isLoadingTestPlayers = true;
            _testPlayersLoadError = null;
            Repaint();

            try
            {
                EnsureEditorApiClient();

                if (_editorApiClient == null)
                {
                    _testPlayersLoadError = "Failed to create API client. Check your configuration.";
                    return;
                }

                var players = await _editorApiClient.FetchTestPlayersAsync(_windowCancellation.Token);
                _cachedTestPlayers = players?.ToList() ?? new List<TestPlayerInfo>();
                _testPlayersLoadError = null;
                _selectedTestPlayerIndex = _cachedTestPlayers.Count > 0 ? 0 : -1;

                if (_selectedTestPlayerIndex >= 0)
                {
                    FetchSelectedPlayerMemoriesAsync();
                }
            }
            catch (OperationCanceledException)
            {
                // Window closed
            }
            catch (Exception ex)
            {
                _testPlayersLoadError = ex.Message;
            }
            finally
            {
                _isLoadingTestPlayers = false;
                Repaint();
            }
        }

        private async void FetchSelectedPlayerMemoriesAsync()
        {
            if (_selectedTestPlayerIndex < 0 || _selectedTestPlayerIndex >= _cachedTestPlayers.Count)
                return;

            var player = _cachedTestPlayers[_selectedTestPlayerIndex];

            _isLoadingMemories = true;
            _memoryLoadError = null;
            Repaint();

            try
            {
                EnsureEditorApiClient();

                _selectedPlayerMemories = await _editorApiClient.FetchTestPlayerMemoriesAsync(
                    player.id, cancellationToken: _windowCancellation.Token);
            }
            catch (OperationCanceledException)
            {
                // Window closed
            }
            catch (Exception ex)
            {
                _memoryLoadError = ex.Message;
                _selectedPlayerMemories = null;
            }
            finally
            {
                _isLoadingMemories = false;
                Repaint();
            }
        }

        private async void ClearTestPlayerMemoriesAsync(string testPlayerId)
        {
            _isLoadingMemories = true;
            Repaint();

            try
            {
                EnsureEditorApiClient();

                int deletedCount = await _editorApiClient.ClearTestPlayerMemoriesAsync(testPlayerId, cancellationToken: _windowCancellation.Token);

                EditorUtility.DisplayDialog("Memories Cleared", $"Deleted {deletedCount} memories.", "OK");
            }
            catch (OperationCanceledException)
            {
                // Window closed
            }
            catch (Exception ex)
            {
                EditorUtility.DisplayDialog("Error Clearing Memories", ex.Message, "OK");
            }
            finally
            {
                _isLoadingMemories = false;
            }

            if (_windowCancellation.IsCancellationRequested)
                return;

            // Refresh memories and the player list (memory counts). The memory refresh
            // sets and clears the loading flag itself, after the clear has finished.
            FetchSelectedPlayerMemoriesAsync();
            FetchTestPlayersAsync();
            Repaint();
        }

        #endregion

        #region Utility Methods

        private void RefreshNPCCache()
        {
            _cachedNPCs = FindObjectsByType<LoreMindNPC>(FindObjectsSortMode.None);
            _lastNPCCacheTime = Time.realtimeSinceStartup;
        }

        private static string GetDashboardUrl()
        {
            return UI.LoreMindEditorBase.GetSiteBaseUrl() + "/dashboard";
        }

        private string TruncateString(string text, int maxLength)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= maxLength)
                return text ?? "";
            return text.Substring(0, maxLength) + "...";
        }

        private string FormatDateTime(string isoDateTime)
        {
            if (DateTime.TryParse(isoDateTime, out DateTime dt))
            {
                return dt.ToLocalTime().ToString("MMM d, yyyy h:mm tt");
            }
            return isoDateTime;
        }

        #endregion
    }
}
#endif
