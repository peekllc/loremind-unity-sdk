#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace Peek.LoreMind.Editor.Scanner
{
    /// <summary>
    /// Lightweight launcher for the Lore Scanner window.
    /// Shown as a tab in the LoreMind Control Panel.
    /// </summary>
    public static class ScannerTab
    {
        public static bool NeedsRepaint => false;

        public static void DrawTab(EditorWindow window)
        {
            EditorGUILayout.Space(16);
            EditorGUILayout.HelpBox(
                "The Lore Scanner discovers lore across your game files, uploads your selection to LoreMind, " +
                "and uses AI to extract and structure it \u2014 building your NPC knowledge library automatically.",
                MessageType.Info);
            EditorGUILayout.Space(8);
            if (GUILayout.Button("Open Lore Scanner", GUILayout.Height(32)))
            {
                LoreMindScannerWindow.ShowWindow();
            }
        }
    }
}
#endif
