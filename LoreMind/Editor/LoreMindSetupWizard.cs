using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Peek.LoreMind.Core;
using Peek.LoreMind.Voice;
#if LOREMIND_WHISPER
using Whisper;
#endif

namespace Peek.LoreMind.Editor
{
    /// <summary>
    /// Setup wizard providing menu items for adding LoreMind components to scenes.
    /// </summary>
    public static class LoreMindSetupWizard
    {
        private const string DASHBOARD_URL = "https://loremind.peekgames.dev";
        private const string DOCS_URL = "https://peekgames.dev/docs/loremind-unity-sdk";
        private const string SUPPORT_URL = "https://peekgames.dev/support";

        #region Add Components Menu Items

        [MenuItem("Tools/LoreMind/Add NPC to Scene", false, 0)]
        [MenuItem("GameObject/LoreMind/NPC", false, 10)]
        public static void CreateNPC()
        {
            var npcObj = new GameObject("LoreMind NPC");
            npcObj.AddComponent<LoreMindNPC>();

            PlaceAtSceneViewPosition(npcObj);
            RegisterUndo(npcObj, "Create LoreMind NPC");
            SelectAndPing(npcObj);

            LoreMindLogger.LogDebug(LogCategory.Setup, "Created LoreMind NPC. Select an Entity Mind in the Inspector.");
        }

        [MenuItem("Tools/LoreMind/Add Player Voice Input to Scene", false, 1)]
        [MenuItem("GameObject/LoreMind/Player Voice Input", false, 11)]
        public static void CreatePlayerVoiceInput()
        {
            // Check if STT is enabled
            var settings = LoreMindProjectSettings.Instance;
            if (settings != null && !settings.enableSTT)
            {
                if (!EditorUtility.DisplayDialog("Voice Input Not Enabled",
                    "Voice input requires Speech-to-Text to be enabled in the project settings.\n\n" +
                    "Would you like to enable it now?",
                    "Enable & Continue", "Cancel"))
                {
                    return;
                }

                settings.enableSTT = true;
                settings.sttProvider = STTProviderType.Whisper;
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssets();
            }

            var inputObj = new GameObject("Player Voice Input");

            inputObj.AddComponent<MicrophoneInputHandler>();
            inputObj.AddComponent<SpeechCaptureController>();
            inputObj.AddComponent<LoreMindVoiceInput>();

            PlaceAtSceneViewPosition(inputObj);
            RegisterUndo(inputObj, "Create Player Voice Input");
            SelectAndPing(inputObj);

            LoreMindLogger.LogDebug(LogCategory.Setup, "Created Player Voice Input. Attach to player or manager object.");

            #if !LOREMIND_WHISPER
            EditorUtility.DisplayDialog("Whisper Package Required",
                "Voice input requires the whisper.unity package.\n\n" +
                "Add it via Package Manager > + > Add package from git URL:\n" +
                LoreMindPackages.WhisperUnityGitUrl + "\n\n" +
                "The LOREMIND_WHISPER define will be added automatically.",
                "OK");
            #else
            if (Object.FindFirstObjectByType<WhisperManager>() == null)
            {
                EditorUtility.DisplayDialog("WhisperManager Required",
                    "Voice input also needs a WhisperManager in your scene.\n\n" +
                    "Add one via Window > LoreMind > Control Panel > Voice > Scene Setup.",
                    "OK");
            }
            #endif
        }

        #endregion

        #region Utility Menu Items

        [MenuItem("Tools/LoreMind/Open Dashboard", false, 20)]
        public static void OpenDashboard()
        {
            Application.OpenURL(DASHBOARD_URL);
        }

        [MenuItem("Tools/LoreMind/Documentation", false, 21)]
        public static void OpenDocumentation()
        {
            Application.OpenURL(DOCS_URL);
        }

        [MenuItem("Tools/LoreMind/Support", false, 22)]
        public static void ContactSupport()
        {
            Application.OpenURL(SUPPORT_URL);
        }

        [MenuItem("Tools/LoreMind/About LoreMind", false, 100)]
        public static void ShowAbout()
        {
            EditorUtility.DisplayDialog("LoreMind",
                "LoreMind - AI-Powered NPCs for Unity\n\n" +
                $"Version: {LoreMindVersion.Current}\n" +
                "By PEEK\n\n" +
                "Give your NPCs intelligent, contextual dialogue\n" +
                "powered by the LoreMind AI platform.\n\n" +
                "Dashboard: loremind.peekgames.dev\n\n" +
                "(c) 2025 PEEK",
                "Close");
        }

        #endregion

        #region Context Menu - Add Component to Existing GameObject

        [MenuItem("CONTEXT/Transform/Add LoreMindNPC")]
        private static void AddNPCToSelected(MenuCommand command)
        {
            var transform = command.context as Transform;
            if (transform == null) return;

            if (transform.GetComponent<LoreMindNPC>() != null)
            {
                EditorUtility.DisplayDialog("Already Added",
                    "This GameObject already has a LoreMindNPC component.",
                    "OK");
                return;
            }

            Undo.AddComponent<LoreMindNPC>(transform.gameObject);
            LoreMindLogger.LogDebug(LogCategory.Setup, $"Added LoreMindNPC to {transform.name}");
        }

        [MenuItem("CONTEXT/Transform/Add LoreMind Voice Input (for Player)")]
        private static void AddVoiceInputToSelected(MenuCommand command)
        {
            var transform = command.context as Transform;
            if (transform == null) return;

            if (transform.GetComponent<LoreMindVoiceInput>() != null)
            {
                EditorUtility.DisplayDialog("Already Added",
                    "This GameObject already has voice input components.",
                    "OK");
                return;
            }

            // Warn if adding to an NPC (wrong architecture)
            if (transform.GetComponent<LoreMindNPC>() != null)
            {
                if (!EditorUtility.DisplayDialog("Architecture Warning",
                    "Voice input should typically be on the PLAYER or a manager object, not on NPCs.\n\n" +
                    "The player speaks → voice is transcribed → text is sent to the NPC.\n\n" +
                    "Are you sure you want to add voice input to this NPC?",
                    "Add Anyway", "Cancel"))
                {
                    return;
                }
            }

            // Add required components
            if (transform.GetComponent<MicrophoneInputHandler>() == null)
                Undo.AddComponent<MicrophoneInputHandler>(transform.gameObject);

            if (transform.GetComponent<SpeechCaptureController>() == null)
                Undo.AddComponent<SpeechCaptureController>(transform.gameObject);

            Undo.AddComponent<LoreMindVoiceInput>(transform.gameObject);

            LoreMindLogger.LogDebug(LogCategory.Setup, $"Added Voice Input to {transform.name}.");
        }

        #endregion

        #region Validation

        [MenuItem("Tools/LoreMind/Add Player Voice Input to Scene", true)]
        [MenuItem("GameObject/LoreMind/Player Voice Input", true)]
        private static bool ValidateVoiceMenuItems()
        {
            // Always show menu items, but show warning if Whisper not available
            return true;
        }

        #endregion

        #region Helper Methods

        private static void PlaceAtSceneViewPosition(GameObject obj)
        {
            if (SceneView.lastActiveSceneView != null)
            {
                var camera = SceneView.lastActiveSceneView.camera;
                obj.transform.position = camera.transform.position + camera.transform.forward * 5f;
            }
            else
            {
                obj.transform.position = Vector3.zero;
            }
        }

        private static void RegisterUndo(GameObject obj, string name)
        {
            Undo.RegisterCreatedObjectUndo(obj, name);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }

        private static void SelectAndPing(GameObject obj)
        {
            Selection.activeGameObject = obj;
            EditorGUIUtility.PingObject(obj);
        }

        #endregion
    }
}
