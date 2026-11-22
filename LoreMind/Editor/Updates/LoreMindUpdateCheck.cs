using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Peek.LoreMind.Cloud;
using Peek.LoreMind.Core;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;
using UnityEngine.Networking;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Peek.LoreMind.Editor.Updates
{
    /// <summary>
    /// Tells you when a newer LoreMind version is out.
    ///
    /// LoreMind installs from a Git URL. The latest version is the version in package.json
    /// on the main branch of the public repository. To update, select LoreMind in
    /// Package Manager and click Update.
    /// https://docs.unity3d.com/Manual/upm-git.html
    /// https://docs.unity3d.com/Manual/upm-ui-update.html
    /// https://docs.unity3d.com/ScriptReference/PackageManager.PackageInfo.FindForAssembly.html
    /// </summary>
    internal static class LoreMindUpdateCheck
    {
        internal const string PackageName = "dev.peekgames.loremind";
        internal const string GitUrl = "https://github.com/peekllc/loremind-unity-sdk.git?path=/LoreMind";
        internal const string LatestPackageJsonUrl = "https://raw.githubusercontent.com/peekllc/loremind-unity-sdk/main/LoreMind/package.json";
        internal const string ReleasesUrl = "https://github.com/peekllc/loremind-unity-sdk/releases";
        internal const string InstallDocsUrl = "https://www.peekgames.dev/docs/loremind-unity-sdk/installation";

        /// <summary>
        /// Optional: where to read the latest package.json instead (an https or file:// URL),
        /// to try a release before it is on the main branch.
        /// </summary>
        internal const string LatestUrlVariable = "LOREMIND_UPDATE_URL";

        private const long MaxResponseBytes = 64 * 1024;
        private const int RequestTimeoutSeconds = 15;

        internal const string DailyCheckPrefKey = "LoreMind_UpdateCheckDaily";
        internal const string LastCheckPrefKey = "LoreMind_UpdateCheckLast";
        internal const string LatestVersionPrefKey = "LoreMind_UpdateCheckLatest";
        private static readonly TimeSpan DailyCheckInterval = TimeSpan.FromHours(24);

#if UNITY_6000_1_OR_NEWER
        internal const string PackageManagerMenu = "Window > Package Management > Package Manager";
#else
        internal const string PackageManagerMenu = "Window > Package Manager";
#endif

#if UNITY_6000_0_OR_NEWER
        internal const string GitUrlMenuItem = "+ > Install package from git URL";
#else
        internal const string GitUrlMenuItem = "+ > Add package from git URL";
#endif

        /// <summary>How LoreMind is installed, as far as updating goes.</summary>
        internal enum InstallKind
        {
            /// <summary>From a Git URL: Package Manager updates it.</summary>
            Git,

            /// <summary>Any other way: install from the Git URL to get updates.</summary>
            Other,
        }

        /// <summary>What a check found.</summary>
        internal sealed class Result
        {
            public bool Succeeded;
            public bool UpdateAvailable;
            public string CurrentVersion;
            public string LatestVersion;
            public string ReleaseNotesUrl;
            public string Error;
        }

        #region Decisions

        internal static string ReleaseNotesUrl(string version) => ReleasesUrl + "/tag/v" + version;

        internal static string LatestUrl(string overrideValue) =>
            string.IsNullOrWhiteSpace(overrideValue) ? LatestPackageJsonUrl : overrideValue.Trim();

        internal static Result Decide(string currentVersion, string latestVersion)
        {
            if (!LoreMindSemVer.TryParse(latestVersion, out var latest))
                return Failed(currentVersion, "Could not read the latest version.");

            bool newer = !LoreMindSemVer.TryParse(currentVersion, out var current) || latest.CompareTo(current) > 0;
            return new Result
            {
                Succeeded = true,
                UpdateAvailable = newer,
                CurrentVersion = currentVersion,
                LatestVersion = latest.ToString(),
                ReleaseNotesUrl = ReleaseNotesUrl(latest.ToString()),
            };
        }

        internal static Result Failed(string currentVersion, string error)
        {
            return new Result { Succeeded = false, CurrentVersion = currentVersion, Error = error };
        }

        /// <summary>The result of the last check, or null when there is none.</summary>
        internal static Result FromCache(string currentVersion, string cachedLatestVersion)
        {
            return LoreMindSemVer.TryParse(cachedLatestVersion, out _)
                ? Decide(currentVersion, cachedLatestVersion)
                : null;
        }

        /// <summary>"Update available: vX (current: vY)", or null when there is no update.</summary>
        internal static string Notice(Result result)
        {
            return result != null && result.Succeeded && result.UpdateAvailable
                ? $"Update available: v{result.LatestVersion} (current: v{result.CurrentVersion})"
                : null;
        }

        internal static InstallKind KindOf(PackageSource source) =>
            source == PackageSource.Git ? InstallKind.Git : InstallKind.Other;

        /// <summary>The revision after "#" in a Git package ID ("main", "v1.0.10"), or "".</summary>
        internal static string GitRevision(string packageId)
        {
            if (string.IsNullOrEmpty(packageId))
                return string.Empty;

            int hash = packageId.LastIndexOf('#');
            return hash >= 0 ? packageId.Substring(hash + 1).Trim() : string.Empty;
        }

        /// <summary>
        /// The Git URL that installs <see cref="Result.LatestVersion"/>: with the release tag
        /// when this project uses a fixed version, otherwise the plain URL.
        /// </summary>
        internal static string GitUrlToInstall(Result result, InstallKind kind, string gitRevision)
        {
            bool fixedVersion = kind == InstallKind.Git && LoreMindSemVer.TryParse(gitRevision, out _);
            return fixedVersion && result != null && !string.IsNullOrEmpty(result.LatestVersion)
                ? GitUrl + "#v" + result.LatestVersion
                : GitUrl;
        }

        /// <summary>How to install <see cref="Result.LatestVersion"/> in this project.</summary>
        internal static string Instructions(Result result, InstallKind kind, string gitRevision)
        {
            if (result == null || !result.UpdateAvailable)
                return null;

            if (kind == InstallKind.Git && !LoreMindSemVer.TryParse(gitRevision, out _))
                return $"To update, open {PackageManagerMenu}, select LoreMind and click Update " +
                       "(if there is no Update button, it is in the Manage menu).";

            if (kind == InstallKind.Git)
                return $"This project uses a fixed LoreMind version ({gitRevision}). To update, open {PackageManagerMenu}, " +
                       $"choose {GitUrlMenuItem} and enter:\n{GitUrlToInstall(result, kind, gitRevision)}";

            return $"To get updates, install LoreMind from its Git URL: open {PackageManagerMenu}, " +
                   $"choose {GitUrlMenuItem} and enter:\n{GitUrl}\nSee the installation guide for details.";
        }

        [Serializable]
        private class PackageJson
        {
            public string name;
            public string version;
        }

        /// <summary>The version in LoreMind's package.json, or null.</summary>
        internal static string ParsePackageJsonVersion(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return null;

            PackageJson package;
            try
            {
                package = JsonUtility.FromJson<PackageJson>(json);
            }
            catch (ArgumentException)
            {
                return null;
            }

            if (package == null || (!string.IsNullOrEmpty(package.name) && package.name != PackageName))
                return null;

            return LoreMindSemVer.TryParse(package.version, out var version) ? version.ToString() : null;
        }

        internal static string FormatCheckTime(DateTime utc) =>
            utc.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture);

        /// <summary>True when the last check is a day old, unreadable, missing, or in the future.</summary>
        internal static bool IsDailyCheckDue(string lastCheck, DateTime nowUtc)
        {
            if (string.IsNullOrEmpty(lastCheck) ||
                !DateTime.TryParse(lastCheck, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var last))
                return true;

            TimeSpan elapsed = nowUtc - last.ToUniversalTime();
            return elapsed < TimeSpan.Zero || elapsed >= DailyCheckInterval;
        }

        #endregion

        #region Installed package

        /// <summary>The installed LoreMind package, or null when the SDK is not installed as a package.</summary>
        internal static PackageInfo FindInstalledPackage() => PackageInfo.FindForAssembly(typeof(LoreMindNPC).Assembly);

        internal static string InstalledVersion()
        {
            var info = FindInstalledPackage();
            return info != null ? info.version : LoreMindVersion.Current;
        }

        /// <summary>How LoreMind is installed, in a few words for the Control Panel.</summary>
        internal static string DescribeInstall(PackageInfo info)
        {
            if (info == null)
                return "Assets folder";

            switch (info.source)
            {
                case PackageSource.Git: return "Git URL";
                case PackageSource.Registry: return "package registry";
                case PackageSource.LocalTarball: return "package file (.tgz)";
                case PackageSource.Embedded: return "Packages folder";
                case PackageSource.Local: return "local folder";
                default: return "Package Manager";
            }
        }

        /// <summary>How to update this project to <paramref name="result"/>'s version.</summary>
        internal static string InstructionsForThisProject(Result result)
        {
            var info = FindInstalledPackage();
            return Instructions(result, KindOf(info), GitRevision(info?.packageId));
        }

        /// <summary>The Git URL that installs <paramref name="result"/>'s version in this project.</summary>
        internal static string GitUrlForThisProject(Result result)
        {
            var info = FindInstalledPackage();
            return GitUrlToInstall(result, KindOf(info), GitRevision(info?.packageId));
        }

        private static InstallKind KindOf(PackageInfo info) => info != null ? KindOf(info.source) : InstallKind.Other;

        /// <summary>Opens Package Manager with LoreMind selected.</summary>
        internal static void OpenPackageManager()
        {
            UnityEditor.PackageManager.UI.Window.Open(PackageName);
        }

        #endregion

        #region Check

        internal static bool DailyCheckEnabled
        {
            get => LoreMindEditorPrefs.GetBool(DailyCheckPrefKey, true);
            set => LoreMindEditorPrefs.SetBool(DailyCheckPrefKey, value);
        }

        /// <summary>The result of the last check in this project, or null.</summary>
        internal static Result CachedResult() =>
            FromCache(InstalledVersion(), LoreMindEditorPrefs.GetString(LatestVersionPrefKey));

        /// <summary>Looks for a newer version. Never throws; a failure is in <see cref="Result.Error"/>.</summary>
        internal static async Task<Result> CheckAsync(CancellationToken cancellationToken)
        {
            string current = InstalledVersion();
            try
            {
                string latest = await FetchLatestVersionAsync(cancellationToken);
                if (latest == null)
                    return Failed(current, "Could not read the latest version. Check your internet connection.");

                LoreMindEditorPrefs.SetString(LatestVersionPrefKey, latest);
                return Decide(current, latest);
            }
            catch (Exception e) when (!(e is OperationCanceledException))
            {
                return Failed(current, e.Message);
            }
        }

        private static async Task<string> FetchLatestVersionAsync(CancellationToken cancellationToken)
        {
            string url = LatestUrl(Environment.GetEnvironmentVariable(LatestUrlVariable));
            using (var request = UnityWebRequest.Get(url))
            {
                request.timeout = RequestTimeoutSeconds;

                var outcome = await LoreMindHttp.SendAsync(request, MaxResponseBytes, cancellationToken);
                if (outcome != LoreMindHttp.Outcome.Completed || request.result != UnityWebRequest.Result.Success)
                    return null;

                return ParsePackageJsonVersion(request.downloadHandler.text);
            }
        }

        #endregion

        #region Daily check

        [InitializeOnLoadMethod]
        private static void ScheduleDailyCheck()
        {
            if (Application.isBatchMode)
                return;

            EditorApplication.delayCall += RunDailyCheckIfDue;
        }

        private static async void RunDailyCheckIfDue()
        {
            try
            {
                if (!DailyCheckEnabled)
                    return;

                DateTime now = DateTime.UtcNow;
                if (!IsDailyCheckDue(LoreMindEditorPrefs.GetString(LastCheckPrefKey), now))
                    return;

                LoreMindEditorPrefs.SetString(LastCheckPrefKey, FormatCheckTime(now));

                var result = await CheckAsync(CancellationToken.None);
                string notice = Notice(result);
                if (notice != null)
                {
                    Debug.Log($"[LoreMind] {notice}. {InstructionsForThisProject(result)}\nRelease notes: {result.ReleaseNotesUrl}");
                }
            }
            catch (Exception e)
            {
                // A quiet check: never interrupt work in the Editor
                LoreMindLogger.LogDebug(LogCategory.Setup, $"[LoreMind] Update check skipped: {e.Message}");
            }
        }

        #endregion
    }
}
