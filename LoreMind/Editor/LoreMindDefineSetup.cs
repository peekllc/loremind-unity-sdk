#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;

namespace Peek.LoreMind.Editor
{
    /// <summary>
    /// Cleans up stale scripting define symbols from PlayerSettings.
    /// The asmdef versionDefines entries handle adding defines when packages are present.
    /// This script only REMOVES defines that were added by a previous version of this file
    /// and are no longer needed (prevents chicken-and-egg compile errors).
    ///
    /// Every build target is cleaned, not only the selected one: a leftover
    /// LOREMIND_WHISPER on another target (for example Android) would compile the
    /// microphone code into that build and add the RECORD_AUDIO permission to a
    /// text-only game.
    /// </summary>
    [InitializeOnLoad]
    public static class LoreMindDefineSetup
    {
        // Defines that are now managed by asmdef versionDefines and should be
        // removed from PlayerSettings if present (legacy cleanup).
        private static readonly string[] StaleDefines = new[]
        {
            "LOREMIND_WHISPER",
        };

        static LoreMindDefineSetup()
        {
            CleanupStaleDefines(TargetsToClean(),
                PlayerSettings.GetScriptingDefineSymbols,
                PlayerSettings.SetScriptingDefineSymbols);
        }

        /// <summary>
        /// Every named build target this Editor knows: one per build target group, plus
        /// the Dedicated Server target (which shares the Standalone group). Groups of
        /// removed platforms, for which <see cref="NamedBuildTarget.FromBuildTargetGroup"/>
        /// throws ArgumentException, are skipped.
        /// https://docs.unity3d.com/ScriptReference/Build.NamedBuildTarget.html
        /// https://docs.unity3d.com/ScriptReference/PlayerSettings.GetScriptingDefineSymbols.html
        /// </summary>
        internal static List<NamedBuildTarget> TargetsToClean()
        {
            var targets = new List<NamedBuildTarget>();
            foreach (BuildTargetGroup group in Enum.GetValues(typeof(BuildTargetGroup)))
            {
                if (group == BuildTargetGroup.Unknown)
                    continue;

                NamedBuildTarget target;
                try
                {
                    target = NamedBuildTarget.FromBuildTargetGroup(group);
                }
                catch (ArgumentException)
                {
                    continue; // a removed platform: nothing can be built for it
                }

                if (!string.IsNullOrEmpty(target.TargetName) && !targets.Contains(target))
                    targets.Add(target);
            }

            if (!targets.Contains(NamedBuildTarget.Server))
                targets.Add(NamedBuildTarget.Server);

            return targets;
        }

        /// <summary>
        /// Removes the stale defines from each target's scripting define symbols and
        /// writes back only the targets that changed. Returns how many changed.
        /// </summary>
        internal static int CleanupStaleDefines(IEnumerable<NamedBuildTarget> targets,
            Func<NamedBuildTarget, string> getDefines, Action<NamedBuildTarget, string> setDefines)
        {
            int changed = 0;
            foreach (var target in targets)
            {
                string cleaned = RemoveStaleDefines(getDefines(target));
                if (cleaned == null)
                    continue;

                setDefines(target, cleaned);
                changed++;
            }
            return changed;
        }

        /// <summary>
        /// The define list without the stale defines, in the same order, or null when it
        /// contains none of them.
        /// </summary>
        internal static string RemoveStaleDefines(string defines)
        {
            if (string.IsNullOrEmpty(defines))
                return null;

            var all = defines.Split(';').Where(d => !string.IsNullOrEmpty(d)).ToList();
            var kept = all.Where(d => !StaleDefines.Contains(d)).ToList();
            return kept.Count == all.Count ? null : string.Join(";", kept);
        }
    }
}
#endif
