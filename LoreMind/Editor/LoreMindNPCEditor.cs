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
using Peek.LoreMind.Context;

namespace Peek.LoreMind.Editor
{
    /// <summary>
    /// Custom inspector for LoreMindNPC with cloud Entity Mind selection and context configuration.
    /// </summary>
    [CustomEditor(typeof(LoreMindNPC))]
    public class LoreMindNPCEditor : UnityEditor.Editor
    {
        private LoreMindNPC _npc;

        // Styles
        private GUIStyle _headerStyle;
        private GUIStyle _sectionBoxStyle;
        private GUIStyle _previewBoxStyle;
        private Color _activeColor = new Color(0.3f, 0.8f, 0.3f);
        private Color _warningColor = new Color(0.9f, 0.7f, 0.2f);
        private Color _errorColor = new Color(0.8f, 0.3f, 0.3f);
        private Color _inactiveColor = new Color(0.5f, 0.5f, 0.5f);

        // Persistent cache (ScriptableObject)
        private EntityMindCache Cache => EntityMindCache.Instance;

        // Loading state
        private static bool _isLoading = false;
        private static string _loadError = null;

        // Editor API client for fetching Entity Minds
        private EditorApiClient _editorApiClient;

        // UI state
        private string _testInput = "Hello! What can you tell me about this place?";
        private bool _showTestSection = false;
        private bool _showCharacterPreview = false;
        private bool _showContextAwareness = false;
        private bool _showLongTermMemory = false;
        private bool _showContextSection = false;

        // Context foldout states
        private bool _showContextLocation = true;
        private bool _showContextEnvironment = true;
        private bool _showContextSurroundings = false;
        private bool _showContextSituation = false;
        private bool _showContextNpcState = true;
        private bool _showContextPlayer = false;
        private bool _showContextCustom = false;



        private void OnEnable()
        {
            _npc = (LoreMindNPC)target;

            var settings = LoreMindProjectSettings.Instance;

            // Only auto-fetch if fully configured
            if (settings != null && settings.IsEditorConfigured && Cache.NeedsRefresh())
            {
                FetchEntityMindsAsync();
            }

        }

        public override void OnInspectorGUI()
        {
            InitializeStyles();
            serializedObject.Update();

            // Project configuration check
            DrawProjectConfiguration();

            EditorGUILayout.Space(16);

            // Entity Mind selector
            DrawEntityMindSelector();

            EditorGUILayout.Space(16);

            // Character preview
            DrawCharacterPreview();

            EditorGUILayout.Space(16);

            // Knowledge gating
            DrawKnowledgeGatingSection();

            EditorGUILayout.Space(16);

            // Context configuration
            DrawContextSection();

            EditorGUILayout.Space(16);

            // Context awareness (auto-sensing)
            DrawContextAwarenessSection();

            EditorGUILayout.Space(16);

            // Long-term memory (Server Mediated mode)
            DrawLongTermMemorySection();

            EditorGUILayout.Space(16);

            // Events
            DrawEvents();

            EditorGUILayout.Space(16);

            // Test section
            DrawTestSection();

            EditorGUILayout.Space(16);

            // Runtime status
            DrawRuntimeStatus();

            serializedObject.ApplyModifiedProperties();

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

            if (_sectionBoxStyle == null)
            {
                _sectionBoxStyle = new GUIStyle(EditorStyles.helpBox)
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

        private void DrawProjectConfiguration()
        {
            var settings = LoreMindProjectSettings.Instance;
            bool isConfigured = settings != null && settings.IsEditorConfigured;

            if (!isConfigured)
            {
                EditorGUILayout.HelpBox(
                    "LoreMind not configured.\n\n" +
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
            EditorGUILayout.LabelField("Entity Mind", _headerStyle);

            var settings = LoreMindProjectSettings.Instance;
            bool isConfigured = settings != null && settings.IsEditorConfigured;

            if (!isConfigured)
            {
                EditorGUILayout.HelpBox("Configure Editor API Key to select Entity Minds", MessageType.Info);
                return;
            }

            EditorGUILayout.BeginVertical(_sectionBoxStyle);

            // Refresh button row
            EditorGUILayout.BeginHorizontal();

            EditorGUI.BeginDisabledGroup(_isLoading);
            if (GUILayout.Button(_isLoading ? "Loading..." : "Refresh", GUILayout.Width(80)))
            {
                FetchEntityMindsAsync();
            }
            EditorGUI.EndDisabledGroup();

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
                    "No Entity Minds found.\n\n" +
                    "Create Entity Minds in your LoreMind Dashboard.",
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
            var entityMindIdProp = serializedObject.FindProperty("_entityMindId");
            string currentId = entityMindIdProp.stringValue;
            var cachedMinds = Cache.GetAll();

            // Build dropdown options
            var options = new List<string> { "(Select Entity Mind)" };
            options.AddRange(cachedMinds.Select(m => m.entityName));

            // Find current selection
            int currentIndex = 0;
            EntityMindInfo currentMind = null;
            if (!string.IsNullOrEmpty(currentId))
            {
                var index = cachedMinds.FindIndex(m => m.id == currentId);
                if (index >= 0)
                {
                    currentIndex = index + 1;
                    currentMind = cachedMinds[index];
                }
            }

            EditorGUI.BeginChangeCheck();
            int newIndex = EditorGUILayout.Popup("Select", currentIndex, options.ToArray());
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

            // Show character name and ID for debugging
            if (!string.IsNullOrEmpty(currentId) && currentMind != null)
            {
                EditorGUILayout.LabelField($"Character: {currentMind.entityName}", EditorStyles.miniLabel);
                EditorGUILayout.LabelField($"ID: {TruncateForDisplay(currentId, 30)}", EditorStyles.miniLabel);
            }
        }

        private Vector2 _characterPreviewScroll;

        private void DrawCharacterPreview()
        {
            var entityMindIdProp = serializedObject.FindProperty("_entityMindId");
            string currentId = entityMindIdProp.stringValue;

            if (string.IsNullOrEmpty(currentId))
                return;

            var selectedMind = Cache.GetById(currentId);
            if (selectedMind == null)
            {
                EditorGUILayout.HelpBox(
                    "Selected Entity Mind not in cache. Click Refresh.",
                    MessageType.Warning);
                return;
            }

            _showCharacterPreview = EditorGUILayout.Foldout(_showCharacterPreview, "Character Preview", true, EditorStyles.foldoutHeader);

            if (!_showCharacterPreview)
                return;

            EditorGUILayout.BeginVertical(_previewBoxStyle);

            _characterPreviewScroll = EditorGUILayout.BeginScrollView(_characterPreviewScroll, GUILayout.MaxHeight(300));

            if (!string.IsNullOrEmpty(selectedMind.entityName))
                DrawPreviewField("Name", selectedMind.entityName);

            if (!string.IsNullOrEmpty(selectedMind.role))
                DrawPreviewField("Role", selectedMind.role);

            if (!string.IsNullOrEmpty(selectedMind.personality))
                DrawPreviewField("Personality", selectedMind.personality);

            if (!string.IsNullOrEmpty(selectedMind.speakingStyle))
                DrawPreviewField("Speaking Style", selectedMind.speakingStyle);

            if (selectedMind.knowledgeTags != null && selectedMind.knowledgeTags.Length > 0)
                DrawPreviewField("Knowledge", string.Join(", ", selectedMind.knowledgeTags));

            EditorGUILayout.EndScrollView();

            EditorGUILayout.Space(4);

            if (GUILayout.Button("Edit in Dashboard", GUILayout.Height(24)))
            {
                Application.OpenURL($"{GetSiteBaseUrl()}/dashboard/lore/minds");
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawPreviewField(string label, string value)
        {
            EditorGUILayout.LabelField(label, EditorStyles.miniBoldLabel);
            EditorGUILayout.LabelField(value, EditorStyles.wordWrappedLabel);
            GUILayout.Space(4);
        }

        private bool _showKnowledgeGating = false;

        private void DrawKnowledgeGatingSection()
        {
            var entityMindIdProp = serializedObject.FindProperty("_entityMindId");
            string currentId = entityMindIdProp.stringValue;

            if (string.IsNullOrEmpty(currentId))
                return;

            var selectedMind = Cache.GetById(currentId);
            if (selectedMind == null || selectedMind.knowledgeTags == null || selectedMind.knowledgeTags.Length == 0)
                return;

            _showKnowledgeGating = EditorGUILayout.Foldout(_showKnowledgeGating, "Knowledge Gating", true, EditorStyles.foldoutHeader);

            if (!_showKnowledgeGating)
                return;

            EditorGUILayout.BeginVertical(_previewBoxStyle);

            EditorGUILayout.LabelField("Entity Mind Tags", EditorStyles.miniBoldLabel);
            EditorGUILayout.LabelField(string.Join(", ", selectedMind.knowledgeTags), EditorStyles.wordWrappedLabel);
            GUILayout.Space(8);

            var activeTagsProp = serializedObject.FindProperty("_activeKnowledgeTags");

            EditorGUILayout.LabelField("Active Knowledge Tags (Runtime Override)", EditorStyles.miniBoldLabel);
            EditorGUILayout.HelpBox(
                "Select a default subset of tags. At runtime, game code can override via ActiveKnowledgeTags property. Leave empty to use all Entity Mind tags.",
                MessageType.Info);

            // Show toggle for each Entity Mind tag
            var currentActive = new HashSet<string>();
            for (int i = 0; i < activeTagsProp.arraySize; i++)
            {
                currentActive.Add(activeTagsProp.GetArrayElementAtIndex(i).stringValue);
            }

            bool changed = false;
            foreach (var tag in selectedMind.knowledgeTags)
            {
                bool wasActive = currentActive.Contains(tag);
                bool isActive = EditorGUILayout.ToggleLeft(tag, wasActive);
                if (isActive != wasActive)
                {
                    changed = true;
                    if (isActive)
                        currentActive.Add(tag);
                    else
                        currentActive.Remove(tag);
                }
            }

            if (changed)
            {
                activeTagsProp.arraySize = currentActive.Count;
                int idx = 0;
                foreach (var tag in currentActive)
                {
                    activeTagsProp.GetArrayElementAtIndex(idx).stringValue = tag;
                    idx++;
                }
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawContextAwarenessSection()
        {
            _showContextAwareness = EditorGUILayout.Foldout(_showContextAwareness, "Context Awareness", true, EditorStyles.foldoutHeader);

            if (!_showContextAwareness)
                return;

            EditorGUILayout.BeginVertical(_sectionBoxStyle);

            EditorGUILayout.HelpBox(
                "Enable automatic context gathering from the game world. NPCs will sense nearby entities and sync with global state.",
                MessageType.None);

            EditorGUILayout.Space(8);

            // Auto-Sense Nearby toggle
            var autoSenseNearbyProp = serializedObject.FindProperty("_autoSenseNearby");
            EditorGUILayout.PropertyField(autoSenseNearbyProp,
                new GUIContent("Auto-Sense Nearby", "Automatically detect nearby characters and objects with ContextTag components"));

            if (autoSenseNearbyProp.boolValue)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(serializedObject.FindProperty("_senseRadius"),
                    new GUIContent("Sense Radius", "Detection radius in meters"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("_senseLayers"),
                    new GUIContent("Sense Layers", "Which layers to detect entities on"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("_maxNearbyEntities"),
                    new GUIContent("Max Entities", "Maximum number of nearby entities to include in context"));
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.Space(8);

            // Sync Global Context toggle
            var syncGlobalContextProp = serializedObject.FindProperty("_syncGlobalContext");
            EditorGUILayout.PropertyField(syncGlobalContextProp,
                new GUIContent("Sync Global Context", "Include time, weather, and world events from GlobalContextManager.Instance when this NPC responds. Your game systems push state (e.g. from your day/night cycle), and synced NPCs read it at conversation time."));

            if (syncGlobalContextProp.boolValue)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(serializedObject.FindProperty("_maxRecentEvents"),
                    new GUIContent("Max Events", "Maximum number of recent events to include"));

                // Show GlobalContextManager status
                var globalManager = Context.GlobalContextManager.Instance;
                EditorGUI.BeginDisabledGroup(true);
                if (globalManager.HasAnyContext())
                    EditorGUILayout.LabelField("Global Context", globalManager.TimeOfDay != "" ? globalManager.TimeOfDay : "Set", EditorStyles.miniLabel);
                else
                    EditorGUILayout.LabelField("Global Context", "No values set", EditorStyles.miniLabel);
                EditorGUI.EndDisabledGroup();

                // Guidance when no context is set
                if (!globalManager.HasAnyContext() && !Application.isPlaying)
                {
                    EditorGUILayout.HelpBox(
                        "Push global state from your game systems:\n\n" +
                        "  GlobalContextManager.Instance.SetTimeOfDay(\"evening\");\n" +
                        "  GlobalContextManager.Instance.AddWorldEvent(\"The king has fallen\");\n\n" +
                        "Synced NPCs read this context when a player talks to them.\n" +
                        "See Examples/Scripts/DemoGameManager.cs or Documentation.md > GlobalContextManager.",
                        MessageType.Info);
                }

                EditorGUI.indentLevel--;
            }

            // Runtime status (play mode only)
            if (Application.isPlaying)
            {
                EditorGUILayout.Space(16);
                EditorGUILayout.LabelField("Runtime Status", EditorStyles.boldLabel);

                EditorGUI.BeginDisabledGroup(true);

                // Show nearby entities count
                if (_npc.AutoSenseNearby)
                {
                    int nearbyCount = _npc.NearbyEntities?.Count ?? 0;
                    EditorGUILayout.LabelField("Nearby Entities", nearbyCount.ToString());
                }

                // Show current location zone
                if (_npc.CurrentLocationZone != null)
                {
                    EditorGUILayout.LabelField("Current Location", _npc.CurrentLocationZone.LocationName);
                }
                else
                {
                    EditorGUILayout.LabelField("Current Location", "(none)");
                }

                EditorGUI.EndDisabledGroup();
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawLongTermMemorySection()
        {
            _showLongTermMemory = EditorGUILayout.Foldout(_showLongTermMemory, "Long-Term Memory", true, EditorStyles.foldoutHeader);

            if (!_showLongTermMemory)
                return;

            EditorGUILayout.BeginVertical(_sectionBoxStyle);

            var settings = LoreMindProjectSettings.Instance;

            // Memory retrieval
            var memoryRetrievalProp = serializedObject.FindProperty("_enableMemoryRetrieval");
            EditorGUILayout.PropertyField(memoryRetrievalProp,
                new GUIContent("Retrieve Memories", "NPC recalls past interactions with this player before responding"));

            EditorGUILayout.HelpBox(
                "LoreMind stores memories for requests with a playerId when long-term memory is on for your project " +
                "(set by LoreMind support; not available for projects marked Players under 18).",
                MessageType.None);

            if (memoryRetrievalProp.boolValue)
            {
                EditorGUILayout.Space(8);

                // Show active test player info
                DrawActiveTestPlayerInfo(settings);
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawActiveTestPlayerInfo(LoreMindProjectSettings settings)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUILayout.LabelField("Active Test Player", EditorStyles.boldLabel);

            if (settings.UseCustomPlayerId)
            {
                EditorGUILayout.LabelField($"Custom ID: {settings.TestPlayerId}", EditorStyles.miniLabel);
            }
            else if (!string.IsNullOrEmpty(settings.SelectedTestPlayerDbId))
            {
                EditorGUILayout.LabelField($"Player ID: {settings.TestPlayerId}", EditorStyles.miniLabel);
                EditorGUILayout.LabelField("(Managed in Control Panel)", EditorStyles.miniLabel);
            }
            else
            {
                EditorGUILayout.LabelField("No test player selected", EditorStyles.miniLabel);
            }

            if (GUILayout.Button("Manage Test Players", GUILayout.Height(22)))
            {
                LoreMindControlPanel.ShowWindow();
            }

            EditorGUILayout.EndVertical();
        }


        private void DrawContextSection()
        {
            _showContextSection = EditorGUILayout.Foldout(_showContextSection, "Situational Context (Optional)", true, EditorStyles.foldoutHeader);

            if (!_showContextSection)
                return;

            EditorGUILayout.BeginVertical(_sectionBoxStyle);

            EditorGUILayout.HelpBox(
                "Context gives NPCs awareness of their situation. Update these at runtime to reflect the game world.",
                MessageType.None);

            EditorGUILayout.Space(8);

            var contextProp = serializedObject.FindProperty("_context");

            // Location Group
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(4);
            _showContextLocation = EditorGUILayout.Foldout(_showContextLocation, "Location", true);
            EditorGUILayout.EndHorizontal();
            if (_showContextLocation)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(contextProp.FindPropertyRelative("location"),
                    new GUIContent("Location", "Where the conversation is happening (e.g., 'The Rusty Anvil Tavern')"));
                EditorGUILayout.PropertyField(contextProp.FindPropertyRelative("locationDetails"),
                    new GUIContent("Details", "Additional location description (e.g., 'Crowded, smoky, dim lighting')"));
                EditorGUI.indentLevel--;
            }

            // Environment Group
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(4);
            _showContextEnvironment = EditorGUILayout.Foldout(_showContextEnvironment, "Environment", true);
            EditorGUILayout.EndHorizontal();
            if (_showContextEnvironment)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(contextProp.FindPropertyRelative("timeOfDay"),
                    new GUIContent("Time of Day", "e.g., 'dawn', 'midday', 'dusk', 'night'"));
                EditorGUILayout.PropertyField(contextProp.FindPropertyRelative("weather"),
                    new GUIContent("Weather", "e.g., 'clear', 'rainy', 'stormy', 'foggy'"));
                EditorGUILayout.PropertyField(contextProp.FindPropertyRelative("atmosphere"),
                    new GUIContent("Atmosphere", "e.g., 'peaceful', 'tense', 'festive', 'eerie'"));
                EditorGUI.indentLevel--;
            }

            // Surroundings Group
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(4);
            _showContextSurroundings = EditorGUILayout.Foldout(_showContextSurroundings, "Surroundings", true);
            EditorGUILayout.EndHorizontal();
            if (_showContextSurroundings)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(contextProp.FindPropertyRelative("nearbyCharacters"),
                    new GUIContent("Nearby Characters", "Other characters the NPC can see"));
                EditorGUILayout.PropertyField(contextProp.FindPropertyRelative("nearbyObjects"),
                    new GUIContent("Nearby Objects", "Notable objects in the scene"));
                EditorGUI.indentLevel--;
            }

            // Situation Group
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(4);
            _showContextSituation = EditorGUILayout.Foldout(_showContextSituation, "Situation", true);
            EditorGUILayout.EndHorizontal();
            if (_showContextSituation)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(contextProp.FindPropertyRelative("situation"),
                    new GUIContent("Current Situation", "e.g., 'in_combat', 'shopping', 'exploring'"));
                EditorGUILayout.PropertyField(contextProp.FindPropertyRelative("recentEvents"),
                    new GUIContent("Recent Events", "Events the NPC would know about, newest first"));
                EditorGUI.indentLevel--;
            }

            // NPC State Group
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(4);
            _showContextNpcState = EditorGUILayout.Foldout(_showContextNpcState, "NPC State", true);
            EditorGUILayout.EndHorizontal();
            if (_showContextNpcState)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(contextProp.FindPropertyRelative("npcMood"),
                    new GUIContent("Mood", "NPC's current mood (e.g., 'cheerful', 'suspicious', 'nervous')"));
                EditorGUILayout.PropertyField(contextProp.FindPropertyRelative("npcActivity"),
                    new GUIContent("Activity", "What the NPC is doing (e.g., 'smithing', 'patrolling', 'tending bar')"));
                EditorGUI.indentLevel--;
            }

            // Player Observation Group
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(4);
            _showContextPlayer = EditorGUILayout.Foldout(_showContextPlayer, "Player Observation", true);
            EditorGUILayout.EndHorizontal();
            if (_showContextPlayer)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(contextProp.FindPropertyRelative("playerAppearance"),
                    new GUIContent("Appearance", "What the NPC observes (e.g., 'battle-worn', 'well-equipped')"));
                EditorGUILayout.PropertyField(contextProp.FindPropertyRelative("playerReputation"),
                    new GUIContent("Reputation", "Player's reputation (e.g., 'trusted ally', 'stranger', 'enemy')"));
                EditorGUILayout.PropertyField(contextProp.FindPropertyRelative("playerVisibleItems"),
                    new GUIContent("Visible Items", "Notable items the player is carrying"));
                EditorGUI.indentLevel--;
            }

            // Custom Group
            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(4);
            _showContextCustom = EditorGUILayout.Foldout(_showContextCustom, "Custom", true);
            EditorGUILayout.EndHorizontal();
            if (_showContextCustom)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(contextProp.FindPropertyRelative("custom"),
                    new GUIContent("Custom Context", "Any additional game-specific context (max 500 chars)"));
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawEvents()
        {
            EditorGUILayout.LabelField("Events", _headerStyle);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_onResponseReceived"),
                new GUIContent("On Response", "Fired with response text"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_onResponseComplete"),
                new GUIContent("On Response (Full)", "Fired with the full response when the NPC replies"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_onError"),
                new GUIContent("On Error", "Fired when a request fails"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_onRequestFinished"),
                new GUIContent("On Request Finished", "Fired when a request ends, success or failure (check response.success)"));
        }

        private void DrawTestSection()
        {
            _showTestSection = EditorGUILayout.Foldout(_showTestSection, "Test & Debug", true, EditorStyles.foldoutHeader);

            if (!_showTestSection)
                return;

            EditorGUILayout.BeginVertical(_sectionBoxStyle);

            // Playground button
            if (GUILayout.Button("Open Playground", GUILayout.Height(28)))
            {
                OpenPlayground();
            }

            EditorGUILayout.Space(16);

            // In-editor test
            EditorGUILayout.LabelField("Quick Test (Play Mode)", EditorStyles.boldLabel);

            if (Application.isPlaying)
            {
                if (string.IsNullOrEmpty(_npc.EntityMindId))
                {
                    EditorGUILayout.HelpBox("Select an Entity Mind to test.", MessageType.Warning);
                }
                else
                {
                    _testInput = EditorGUILayout.TextField("Test Input", _testInput);

                    EditorGUI.BeginDisabledGroup(_npc.IsProcessing || string.IsNullOrEmpty(_testInput));
                    if (GUILayout.Button(_npc.IsProcessing ? "Processing..." : "Send Test"))
                    {
                        _npc.Respond(_testInput);
                    }
                    EditorGUI.EndDisabledGroup();

                    // Show last response
                    if (!string.IsNullOrEmpty(_npc.LastResponse))
                    {
                        EditorGUILayout.Space(8);
                        EditorGUILayout.LabelField("Response:", EditorStyles.boldLabel);
                        EditorGUILayout.SelectableLabel(_npc.LastResponse, EditorStyles.textArea, GUILayout.MinHeight(60));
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
            EditorGUILayout.BeginVertical(_sectionBoxStyle);

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Processing", GUILayout.Width(100));

            Color prevColor = GUI.color;
            GUI.color = _npc.IsProcessing ? _activeColor : _inactiveColor;
            EditorGUILayout.LabelField(_npc.IsProcessing ? "ACTIVE" : "Idle", EditorStyles.boldLabel);
            GUI.color = prevColor;

            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
        }

        private void OpenPlayground()
        {
            string baseUrl = $"{GetSiteBaseUrl()}/dashboard/lore/playground";

            if (!string.IsNullOrEmpty(_npc.EntityMindId))
            {
                baseUrl += $"?mindId={UnityWebRequest.EscapeURL(_npc.EntityMindId)}";
            }

            Application.OpenURL(baseUrl);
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
                _loadError = "Please configure Editor API Key in Window > LoreMind > Control Panel";
                return;
            }

            _isLoading = true;
            _loadError = null;

            try
            {
                EnsureEditorApiClient();

                if (_editorApiClient == null)
                {
                    _loadError = "Failed to create API client";
                    return;
                }

                var minds = await _editorApiClient.FetchEntityMindsAsync();

                Cache.UpdateCache(minds);
                _loadError = null;
            }
            catch (Exception ex)
            {
                _loadError = ex.Message;
            }
            finally
            {
                _isLoading = false;
                Repaint();
            }
        }

        #endregion

        #region Utility

        private string TruncateForDisplay(string text, int maxLength)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= maxLength)
                return text ?? "";
            return text.Substring(0, maxLength) + "...";
        }

        private string GetSiteBaseUrl()
        {
            return UI.LoreMindEditorBase.GetSiteBaseUrl();
        }

        #endregion
    }
}
#endif
