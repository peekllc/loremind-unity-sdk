#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using System.Linq;

namespace Peek.LoreMind.Editor
{
    /// <summary>
    /// Ensures LoreMindProjectSettings is included in PreloadedAssets so it loads
    /// automatically in builds (before any scene). Follows the Unity Input System pattern.
    /// </summary>
    public class LoreMindBuildPreprocessor : IPreprocessBuildWithReport
    {
        public int callbackOrder => -10; // Before LoreMindBuildValidator (0)

        public void OnPreprocessBuild(BuildReport report)
        {
            EnsureSettingsInPreloadedAssets();
        }

        internal static void EnsureSettingsInPreloadedAssets()
        {
            var settings = LoreMindProjectSettings.Instance;
            if (settings == null)
                return;

            var preloaded = PlayerSettings.GetPreloadedAssets();
            if (preloaded.Any(a => a is LoreMindProjectSettings))
                return;

            var newPreloaded = preloaded
                .Where(a => a != null)
                .Append(settings)
                .ToArray();

            PlayerSettings.SetPreloadedAssets(newPreloaded);
        }
    }

    // No [InitializeOnLoad] hook: in the Editor the settings load through the
    // AssetDatabase (LoreMindProjectSettings.Instance), so PreloadedAssets only matter
    // for builds. Adding the asset at build time (above) keeps the Editor from
    // creating the settings asset and rewriting ProjectSettings.asset on every load.
}
#endif
