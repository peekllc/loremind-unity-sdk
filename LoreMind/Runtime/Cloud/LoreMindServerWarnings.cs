using Peek.LoreMind.Cloud.Data;
using Peek.LoreMind.Core;
using UnityEngine;

namespace Peek.LoreMind.Cloud
{
    /// <summary>
    /// Shows the server's notes about a successful reply
    /// (<see cref="ResponseMetadata.warnings"/>), for example activeKnowledgeTags the
    /// Entity Mind does not have. Every built-in transport calls it, so a misspelled or
    /// removed tag is visible while developing, whatever the Log Level setting.
    /// </summary>
    internal static class LoreMindServerWarnings
    {
        /// <summary>
        /// Logs each warning in <paramref name="response"/>'s metadata.
        /// </summary>
        internal static void Log(string source, NPCResponse response)
        {
            // https://docs.unity3d.com/ScriptReference/Debug-isDebugBuild.html (true in the Editor)
            Log(source, response, Debug.isDebugBuild);
        }

        /// <param name="debugBuild">
        /// True in the Editor and Development Builds: each warning is a Console warning
        /// even when LoreMind logging is set to Errors or None (upgraded projects keep
        /// None), because the developer must see it to fix the tags. In release builds
        /// the Log Level setting decides.
        /// </param>
        internal static void Log(string source, NPCResponse response, bool debugBuild)
        {
            var warnings = response?.metadata?.warnings;
            if (warnings == null)
                return;

            foreach (string warning in warnings)
            {
                if (string.IsNullOrWhiteSpace(warning))
                    continue;

                string line = $"[{source}] Server warning: {warning}";
                if (debugBuild)
                    Debug.LogWarning($"[LoreMind] [{LogCategory.Lore}] {line}");
                else
                    LoreMindLogger.LogWarning(LogCategory.Lore, line);
            }
        }
    }
}
