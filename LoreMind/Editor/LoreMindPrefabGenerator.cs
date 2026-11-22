using UnityEngine;
using UnityEditor;
using Peek.LoreMind.Core;
using Peek.LoreMind.Voice;

namespace Peek.LoreMind.Editor
{
    /// <summary>
    /// Utility for generating LoreMind prefabs.
    /// Call from Tools > LoreMind > Generate Prefabs.
    /// </summary>
    public static class LoreMindPrefabGenerator
    {
        private const string PREFABS_PATH = "Assets/LoreMind/Prefabs";

        [MenuItem("Tools/LoreMind/Generate Prefabs", false, 50)]
        public static void GenerateAllPrefabs()
        {
            // Ensure prefabs directory exists
            if (!AssetDatabase.IsValidFolder(PREFABS_PATH))
            {
                AssetDatabase.CreateFolder("Assets/LoreMind", "Prefabs");
            }

            int created = 0;
            int skipped = 0;

            // Generate each prefab
            if (GenerateNPCPrefab()) created++; else skipped++;
            if (GeneratePlayerVoiceInputPrefab()) created++; else skipped++;

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorUtility.DisplayDialog("Prefab Generation Complete",
                $"Created: {created} prefabs\nSkipped (already exist): {skipped}",
                "OK");

            // Ping the prefabs folder
            var folder = AssetDatabase.LoadAssetAtPath<Object>(PREFABS_PATH);
            EditorGUIUtility.PingObject(folder);
        }

        private static bool GenerateNPCPrefab()
        {
            string path = $"{PREFABS_PATH}/LoreMind NPC.prefab";

            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
            {
                LoreMindLogger.LogDebug(LogCategory.Editor, $"Skipped: {path} already exists");
                return false;
            }

            var go = new GameObject("LoreMind NPC");
            go.AddComponent<LoreMindNPC>();

            PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);

            LoreMindLogger.LogDebug(LogCategory.Editor, $"Created prefab: {path}");
            return true;
        }

        private static bool GeneratePlayerVoiceInputPrefab()
        {
            string path = $"{PREFABS_PATH}/Player Voice Input.prefab";

            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
            {
                LoreMindLogger.LogDebug(LogCategory.Editor, $"Skipped: {path} already exists");
                return false;
            }

            var go = new GameObject("Player Voice Input");

            go.AddComponent<MicrophoneInputHandler>();
            go.AddComponent<SpeechCaptureController>();
            go.AddComponent<LoreMindVoiceInput>();

            PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);

            LoreMindLogger.LogDebug(LogCategory.Editor, $"Created prefab: {path}");
            return true;
        }

        [MenuItem("Tools/LoreMind/Clear Prefabs", false, 51)]
        public static void ClearPrefabs()
        {
            if (!EditorUtility.DisplayDialog("Clear LoreMind Prefabs",
                "This will delete all prefabs in Assets/LoreMind/Prefabs.\n\nContinue?",
                "Delete", "Cancel"))
            {
                return;
            }

            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { PREFABS_PATH });
            foreach (string guid in guids)
            {
                string prefabPath = AssetDatabase.GUIDToAssetPath(guid);
                AssetDatabase.DeleteAsset(prefabPath);
                LoreMindLogger.LogDebug(LogCategory.Editor, $"Deleted: {prefabPath}");
            }

            AssetDatabase.Refresh();
        }
    }
}
