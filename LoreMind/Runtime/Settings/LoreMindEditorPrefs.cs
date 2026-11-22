#if UNITY_EDITOR
using UnityEditor;

namespace Peek.LoreMind
{
    /// <summary>
    /// Per-project editor preferences using EditorUserSettings (stored in the
    /// project's UserSettings/ folder, which must not be committed).
    ///
    /// Every read and write here also deletes any machine-wide EditorPrefs copy:
    /// <list type="bullet">
    /// <item>this project has no value yet: the machine-wide value is moved in
    /// (written here, then deleted from EditorPrefs);</item>
    /// <item>this project already has a value: this project's value wins and the
    /// machine-wide copy is deleted.</item>
    /// </list>
    /// So an API key from one project never appears in projects opened later.
    ///
    /// An empty value counts as unset: EditorUserSettings has no way to remove a
    /// key, and SetConfigValue(key, null) stores an empty string.
    /// https://docs.unity3d.com/ScriptReference/EditorUserSettings.html
    /// https://docs.unity3d.com/ScriptReference/EditorPrefs.DeleteKey.html
    /// </summary>
    public static class LoreMindEditorPrefs
    {
        public static string GetString(string key, string defaultValue = "")
        {
            string value = EditorUserSettings.GetConfigValue(key);
            if (!string.IsNullOrEmpty(value))
            {
                DeleteMachineWideCopy(key);
                return value;
            }

            // One-time move from the legacy machine-wide EditorPrefs
            if (EditorPrefs.HasKey(key))
            {
                value = EditorPrefs.GetString(key, defaultValue);
                EditorUserSettings.SetConfigValue(key, value);
                EditorPrefs.DeleteKey(key);
                return value;
            }

            return defaultValue;
        }

        public static void SetString(string key, string value)
        {
            EditorUserSettings.SetConfigValue(key, value);
            DeleteMachineWideCopy(key);
        }

        public static bool GetBool(string key, bool defaultValue = false)
        {
            string value = EditorUserSettings.GetConfigValue(key);
            if (!string.IsNullOrEmpty(value))
            {
                DeleteMachineWideCopy(key);
                return value == "1";
            }

            // One-time move from the legacy machine-wide EditorPrefs
            if (EditorPrefs.HasKey(key))
            {
                bool boolValue = EditorPrefs.GetBool(key, defaultValue);
                EditorUserSettings.SetConfigValue(key, boolValue ? "1" : "0");
                EditorPrefs.DeleteKey(key);
                return boolValue;
            }

            return defaultValue;
        }

        public static void SetBool(string key, bool value)
        {
            EditorUserSettings.SetConfigValue(key, value ? "1" : "0");
            DeleteMachineWideCopy(key);
        }

        private static void DeleteMachineWideCopy(string key)
        {
            if (EditorPrefs.HasKey(key))
                EditorPrefs.DeleteKey(key);
        }
    }
}
#endif
