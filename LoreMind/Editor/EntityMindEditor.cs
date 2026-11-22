#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;
using Peek.LoreMind.Core;
using Peek.LoreMind.Cloud;
using Peek.LoreMind.Cloud.Data;

namespace Peek.LoreMind.Editor
{
    /// <summary>
    /// Custom inspector for the legacy EntityMind component, so existing scenes that
    /// still use it keep their Entity Mind dropdown. Obsolete together with EntityMind.
    /// </summary>
    [Obsolete("Inspector for the obsolete EntityMind component.")]
    [CustomEditor(typeof(EntityMind))]
    public class EntityMindEditor : UnityEditor.Editor
    {
        private EntityMind _entityMind;

        // Styles
        private GUIStyle _headerStyle;
        private GUIStyle _statusStyle;
        private GUIStyle _previewBoxStyle;
        private Color _activeColor = new Color(0.3f, 0.8f, 0.3f);
        private Color _warningColor = new Color(0.9f, 0.7f, 0.2f);
        private Color _errorColor = new Color(0.8f, 0.3f, 0.3f);
        private Color _inactiveColor = new Color(0.5f, 0.5f, 0.5f);

        // Persistent cache (ScriptableObject)
        private EntityMindCache Cache => EntityMindCache.Instance;

        // Loading state (not persisted - per-session)
        private static bool _isLoading = false;
        private static string _loadError = null;

        // Editor API client for fetching Entity Minds
        private EditorApiClient _editorApiClient;

        // Test input
        private string _testInput = "Hello! What can you tell me about this place?";
        private bool _showTestSection = true;
        private bool _showCharacterPreview = true;

        private void OnEnable()
        {
            _entityMind = (EntityMind)target;

            var settings = LoreMindProjectSettings.Instance;

            // Only fetch if cache is empty
            // No timer-based refresh - explicit user action required
            if (settings != null && settings.IsEditorConfigured && Cache.NeedsRefresh())
            {
                FetchEntityMindsAsync();
            }
        }

        public override void OnInspectorGUI()
        {
            InitializeStyles();
            serializedObject.Update();

            // Cloud configuration check
            DrawCloudConfiguration();

            EditorGUILayout.Space(16);

            // Entity Mind selector (main feature)
            DrawEntityMindSelector();

            EditorGUILayout.Space(16);

            // Character preview (read-only info from cloud)
            DrawCharacterPreview();

            EditorGUILayout.Space(16);

            // Events
            DrawEvents();

            EditorGUILayout.Space(16);

            // Test section
            DrawTestSection();

            EditorGUILayout.Space(16);

            // Runtime status (play mode only)
            DrawRuntimeStatus();

            serializedObject.ApplyModifiedProperties();

            // Repaint in play mode or while loading
            if (Application.isPlaying || _isLoading)
            {
                Repaint();
            }
        }

        private void InitializeStyles()
        {
            if (_headerStyle == null)
            {
                _headerStyle = new GUIStyle(EditorStyles.boldLabel)
                {
                    fontSize = 12,
                    margin = new RectOffset(0, 0, 16, 4)
                };
            }

            if (_statusStyle == null)
            {
                _statusStyle = new GUIStyle(EditorStyles.helpBox)
                {
                    padding = new RectOffset(16, 16, 12, 12),
                    margin = new RectOffset(0, 0, 4, 8)
                };
            }

            if (_previewBoxStyle == null)
            {
                _previewBoxStyle = new GUIStyle(EditorStyles.helpBox)
                {
                    padding = new RectOffset(12, 12, 8, 8),
                    margin = new RectOffset(0, 0, 4, 8)
                };
            }
        }

        private void DrawCloudConfiguration()
        {
            var settings = LoreMindProjectSettings.Instance;
            bool isConfigured = settings != null && settings.IsEditorConfigured;

            if (!isConfigured)
            {
                EditorGUILayout.HelpBox(
                    "Editor API Key not configured.\n\n" +
                    "Set your Editor API Key in:\n" +
                    "Window > LoreMind > Control Panel",
                    MessageType.Warning);

                if (GUILayout.Button("Open Control Panel"))
                {
                    EditorApplication.ExecuteMenuItem("Window/LoreMind/Control Panel");
                }

                EditorGUILayout.Space(8);
            }
        }

        private void DrawEntityMindSelector()
        {
            EditorGUILayout.LabelField("Cloud Entity Mind", _headerStyle);

            var settings = LoreMindProjectSettings.Instance;
            bool isConfigured = settings != null && settings.IsEditorConfigured;

            if (!isConfigured)
            {
                EditorGUILayout.HelpBox("Configure Editor API Key to select Entity Minds", MessageType.Info);
                return;
            }

            EditorGUILayout.BeginVertical(_statusStyle);

            // Refresh button row
            EditorGUILayout.BeginHorizontal();

            EditorGUI.BeginDisabledGroup(_isLoading);
            if (GUILayout.Button(_isLoading ? "Loading..." : "Refresh", GUILayout.Width(80)))
            {
                FetchEntityMindsAsync();
            }
            EditorGUI.EndDisabledGroup();

            // Show cache status
            if (Cache.HasData && !_isLoading)
            {
                EditorGUILayout.LabelField($"Last synced: {Cache.GetLastSyncedDisplay()}", EditorStyles.miniLabel);
            }

            EditorGUILayout.EndHorizontal();

            // Error display
            if (!string.IsNullOrEmpty(_loadError))
            {
                EditorGUILayout.HelpBox(_loadError, MessageType.Error);
            }

            EditorGUILayout.Space(8);

            // Entity Mind dropdown
            if (Cache.HasData)
            {
                DrawEntityMindDropdown();
            }
            else if (!_isLoading && string.IsNullOrEmpty(_loadError))
            {
                EditorGUILayout.HelpBox(
                    "No Entity Minds found for this project.\n\n" +
                    "Create Entity Minds in the LoreMind Dashboard:\n" +
                    "Dashboard > Lore Intelligence > Entity Minds",
                    MessageType.Info);

                if (GUILayout.Button("Open Dashboard"))
                {
                    Application.OpenURL($"{GetSiteBaseUrl()}/dashboard/lore/minds");
                }
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawEntityMindDropdown()
        {
            var entityMindIdProp = serializedObject.FindProperty("entityMindId");
            string currentId = entityMindIdProp.stringValue;
            var cachedMinds = Cache.GetAll();

            // Build dropdown options
            var options = new List<string> { "(None - Select Entity Mind)" };
            options.AddRange(cachedMinds.Select(m => m.entityName));

            // Find current selection index
            int currentIndex = 0;
            if (!string.IsNullOrEmpty(currentId))
            {
                var index = cachedMinds.FindIndex(m => m.id == currentId);
                if (index >= 0)
                {
                    currentIndex = index + 1; // +1 for "(None)" option
                }
            }

            EditorGUI.BeginChangeCheck();
            int newIndex = EditorGUILayout.Popup("Entity Mind", currentIndex, options.ToArray());
            if (EditorGUI.EndChangeCheck())
            {
                if (newIndex == 0)
                {
                    entityMindIdProp.stringValue = "";
                }
                else
                {
                    var selectedMind = cachedMinds[newIndex - 1];
                    entityMindIdProp.stringValue = selectedMind.id;
                }
            }

            // Show selected mind ID (for debugging)
            if (!string.IsNullOrEmpty(currentId))
            {
                EditorGUILayout.LabelField($"ID: {TruncateForDisplay(currentId, 30)}", EditorStyles.miniLabel);
            }
        }

        private void DrawCharacterPreview()
        {
            var entityMindIdProp = serializedObject.FindProperty("entityMindId");
            string currentId = entityMindIdProp.stringValue;

            if (string.IsNullOrEmpty(currentId))
                return;

            var selectedMind = Cache.GetById(currentId);
            if (selectedMind == null)
            {
                EditorGUILayout.HelpBox(
                    "Selected Entity Mind not found in cache. Click Refresh to reload.",
                    MessageType.Warning);
                return;
            }

            _showCharacterPreview = EditorGUILayout.Foldout(_showCharacterPreview, "Character Preview (from Cloud)", true, EditorStyles.foldoutHeader);

            if (!_showCharacterPreview)
                return;

            EditorGUILayout.BeginVertical(_previewBoxStyle);

            // Character info (read-only)
            EditorGUI.BeginDisabledGroup(true);

            if (!string.IsNullOrEmpty(selectedMind.entityName))
            {
                EditorGUILayout.LabelField("Name", selectedMind.entityName);
            }

            if (!string.IsNullOrEmpty(selectedMind.role))
            {
                EditorGUILayout.LabelField("Role", selectedMind.role);
            }

            if (!string.IsNullOrEmpty(selectedMind.personality))
            {
                EditorGUILayout.LabelField("Personality");
                EditorGUILayout.SelectableLabel(selectedMind.personality, EditorStyles.textArea, GUILayout.MinHeight(40));
            }

            if (!string.IsNullOrEmpty(selectedMind.speakingStyle))
            {
                EditorGUILayout.LabelField("Speaking Style", selectedMind.speakingStyle);
            }

            // Knowledge tags
            if (selectedMind.knowledgeTags != null && selectedMind.knowledgeTags.Length > 0)
            {
                EditorGUILayout.LabelField("Knowledge Tags", string.Join(", ", selectedMind.knowledgeTags));
            }

            EditorGUI.EndDisabledGroup();

            EditorGUILayout.Space(8);

            // Edit in Dashboard button
            if (GUILayout.Button("Edit in Dashboard", GUILayout.Height(24)))
            {
                Application.OpenURL($"{GetSiteBaseUrl()}/dashboard/lore/minds");
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawEvents()
        {
            EditorGUILayout.LabelField("Events", _headerStyle);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_onResponseReceived"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_onResponseReceivedAdvanced"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_onError"));
        }

        private void DrawTestSection()
        {
            _showTestSection = EditorGUILayout.Foldout(_showTestSection, "Test & Debug", true, EditorStyles.foldoutHeader);

            if (!_showTestSection)
                return;

            EditorGUILayout.BeginVertical(_statusStyle);

            // Test in Playground button
            EditorGUILayout.LabelField("Test in Playground", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Test your Entity Mind in the LoreMind Cloud Playground.",
                MessageType.Info);

            if (GUILayout.Button("Open Playground", GUILayout.Height(30)))
            {
                OpenPlayground();
            }

            EditorGUILayout.Space(16);

            // In-editor test (play mode only)
            EditorGUILayout.LabelField("Quick Test (Play Mode)", EditorStyles.boldLabel);

            if (Application.isPlaying)
            {
                if (string.IsNullOrEmpty(_entityMind.entityMindId))
                {
                    EditorGUILayout.HelpBox("Select an Entity Mind to test.", MessageType.Warning);
                }
                else
                {
                    _testInput = EditorGUILayout.TextField("Test Input", _testInput);

                    EditorGUI.BeginDisabledGroup(_entityMind.IsProcessing || string.IsNullOrEmpty(_testInput));
                    if (GUILayout.Button(_entityMind.IsProcessing ? "Processing..." : "Send Test Message"))
                    {
                        _entityMind.Respond(_testInput);
                    }
                    EditorGUI.EndDisabledGroup();

                    // Show last response
                    if (_entityMind.LastResponse != null)
                    {
                        EditorGUILayout.Space(8);
                        EditorGUILayout.LabelField("Last Response:", EditorStyles.boldLabel);
                        EditorGUILayout.SelectableLabel(
                            _entityMind.LastResponse.response ?? "(no response)",
                            EditorStyles.textArea,
                            GUILayout.MinHeight(60));
                    }
                }
            }
            else
            {
                EditorGUILayout.HelpBox("Enter Play Mode to test responses", MessageType.Info);
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawRuntimeStatus()
        {
            if (!Application.isPlaying)
                return;

            EditorGUILayout.LabelField("Runtime Status", _headerStyle);
            EditorGUILayout.BeginVertical(_statusStyle);

            // Processing status
            DrawStatusRow("Processing", _entityMind.IsProcessing);

            EditorGUILayout.EndVertical();
        }

        private void DrawStatusRow(string label, bool isActive)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(label, GUILayout.Width(100));

            Color previousColor = GUI.color;
            GUI.color = isActive ? _activeColor : _inactiveColor;

            EditorGUILayout.LabelField(isActive ? "ACTIVE" : "Inactive", EditorStyles.boldLabel);

            GUI.color = previousColor;
            EditorGUILayout.EndHorizontal();
        }

        private void OpenPlayground()
        {
            // Build playground URL with pre-filled character data
            string baseUrl = $"{GetSiteBaseUrl()}/dashboard/lore/playground";

            // Add entity mind ID if set
            if (!string.IsNullOrEmpty(_entityMind.entityMindId))
            {
                baseUrl += $"?mindId={UnityWebRequestEscape(_entityMind.entityMindId)}";
            }

            Application.OpenURL(baseUrl);
            LoreMindLogger.LogDebug(LogCategory.Lore, $"[EntityMindEditor] Opening playground: {baseUrl}");
        }

        #region API Fetching

        private void EnsureEditorApiClient()
        {
            // One shared factory: validated base URL (GetBaseUrl), never a raw override
            if (_editorApiClient == null)
                _editorApiClient = LoreMindEditorClients.CreateEditorApiClient(LoreMindProjectSettings.Instance);
        }

        private async void FetchEntityMindsAsync()
        {
            var settings = LoreMindProjectSettings.Instance;
            if (settings == null || !settings.IsEditorConfigured)
            {
                _loadError = "Please configure your Editor API Key";
                return;
            }

            _isLoading = true;
            _loadError = null;

            try
            {
                EnsureEditorApiClient();

                if (_editorApiClient == null)
                {
                    _loadError = "Failed to create API client. Check your configuration.";
                    return;
                }

                var minds = await _editorApiClient.FetchEntityMindsAsync();

                Cache.UpdateCache(minds);
                _loadError = null;
                LoreMindLogger.LogDebug(LogCategory.Lore,
                    $"[EntityMindEditor] Fetched {minds?.Length ?? 0} Entity Minds (cached)");
            }
            catch (Exception ex)
            {
                _loadError = ex.Message;
                LoreMindLogger.LogError(LogCategory.Lore,
                    $"[EntityMindEditor] Exception fetching Entity Minds: {ex.Message}");
            }
            finally
            {
                _isLoading = false;
                Repaint();
            }
        }

        #endregion

        #region Utility Methods

        private string UnityWebRequestEscape(string value)
        {
            return UnityEngine.Networking.UnityWebRequest.EscapeURL(value);
        }

        private string TruncateForDisplay(string text, int maxLength)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= maxLength)
                return text ?? "";

            return text.Substring(0, maxLength) + "...";
        }

        /// <summary>
        /// Gets the site base URL (for dashboard links) from settings.
        /// Strips /api/loremind/v1 from the API base URL.
        /// </summary>
        private string GetSiteBaseUrl()
        {
            return UI.LoreMindEditorBase.GetSiteBaseUrl();
        }

        #endregion
    }
}
#endif
