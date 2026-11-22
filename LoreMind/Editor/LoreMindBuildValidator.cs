#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Peek.LoreMind.Cloud;

namespace Peek.LoreMind.Editor
{
    /// <summary>
    /// Build preprocessor that validates LoreMind configuration before building.
    /// Fails player builds that would put a LoreMind server key in the game
    /// (EditorDirect) or send players' requests to an unsafe backend URL.
    /// </summary>
    public class LoreMindBuildValidator : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        /// <summary>The problems found for one build.</summary>
        internal sealed class Result
        {
            public readonly List<string> Errors = new List<string>();
            public readonly List<string> Warnings = new List<string>();
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            var settings = LoreMindProjectSettings.Instance;
            if (settings == null)
                return;

            // Dedicated Server builds are standalone builds with the Server subtarget
            // https://docs.unity3d.com/ScriptReference/Build.Reporting.BuildSummary.GetSubtarget.html
            // https://docs.unity3d.com/Manual/dedicated-server.html
            bool dedicatedServer = report.summary.platformGroup == BuildTargetGroup.Standalone &&
                                   report.summary.GetSubtarget<StandaloneBuildSubtarget>() == StandaloneBuildSubtarget.Server;
            bool developmentBuild = (report.summary.options & BuildOptions.Development) != 0;

            var result = Check(settings.transportMode, settings.customBackendUrl, settings.cloudBaseUrl,
                dedicatedServer, developmentBuild);

            foreach (string warning in result.Warnings)
                Debug.LogWarning("[LoreMind] " + warning);

            if (result.Errors.Count > 0)
                throw new BuildFailedException("[LoreMind] " + string.Join("\n[LoreMind] ", result.Errors));
        }

        /// <summary>
        /// The build checks, separate from Unity's build callbacks.
        /// </summary>
        internal static Result Check(TransportMode mode, string customBackendUrl, string cloudBaseUrl,
            bool dedicatedServer, bool developmentBuild)
        {
            var result = new Result();

            if (mode == TransportMode.EditorDirect)
            {
                if (dedicatedServer)
                {
                    result.Warnings.Add(
                        "Transport mode is 'EditorDirect'. In a Dedicated Server build, LoreMindNPC cannot read the " +
                        "Editor's API key: create a DirectApiTransport with your server key (for example from an " +
                        "environment variable) and pass it to LoreMindNPC.SetTransport(). Set the transport mode to " +
                        "'SetInCode' to remove this warning.");
                }
                else
                {
                    result.Errors.Add(
                        "Transport mode is 'EditorDirect', which only works in the Editor: a game client must never " +
                        "hold a LoreMind server API key. In Window > LoreMind > Control Panel, switch to 'CustomBackend' " +
                        "(send NPC requests through your backend's URL) or, if your code passes its own transport to " +
                        "LoreMindNPC.SetTransport(), to 'SetInCode'.");
                }
            }

            // SetInCode: the game supplies its transport at runtime, so there is no URL
            // in the settings to check. A client build cannot contain DirectApiTransport
            // (it is compiled only for the Editor and UNITY_SERVER), so this cannot put a
            // server key in the game.

            if (mode == TransportMode.CustomBackend)
            {
                if (string.IsNullOrWhiteSpace(customBackendUrl))
                {
                    result.Errors.Add(
                        "Transport mode is 'CustomBackend' but no backend URL is configured. Set your backend URL in " +
                        "Window > LoreMind > Control Panel.");
                }
                else
                {
                    CheckUrl(result, "Custom backend URL", customBackendUrl, developmentBuild);
                }
            }

            // The Base URL override (GetBaseUrl) is read only in the Editor (Editor tools,
            // EditorDirect) and by Dedicated Server code that passes it to a
            // DirectApiTransport. A game client build never uses it, so it is checked only
            // for Dedicated Server builds.
            if (dedicatedServer && !string.IsNullOrWhiteSpace(cloudBaseUrl))
            {
                CheckUrl(result, "LoreMind Base URL override", cloudBaseUrl, developmentBuild);
            }

            return result;
        }

        private static void CheckUrl(Result result, string label, string url, bool developmentBuild)
        {
            // The messages end up in BuildFailedException and the build log (often a CI
            // log), so a user name or password in the URL is never printed.
            string shown = LoreMindUrlPolicy.RedactForLog(url);

            string problem = LoreMindUrlPolicy.Validate(url, allowLoopbackHttp: true);
            if (problem != null)
            {
                result.Errors.Add($"{label} '{shown}' is not allowed: {problem}");
                return;
            }

            if (LoreMindUrlPolicy.IsLoopback(url))
            {
                string message = $"{label} '{shown}' points to this computer (localhost); players cannot reach it.";
                if (developmentBuild)
                    result.Warnings.Add(message + " Allowed because this is a Development Build.");
                else
                    result.Errors.Add(message + " Use your production URL for release builds.");
            }
        }
    }
}
#endif
