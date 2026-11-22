namespace Peek.LoreMind.Core
{
    /// <summary>
    /// Optional packages LoreMind works with, pinned to exact versions.
    /// </summary>
    internal static class LoreMindPackages
    {
        /// <summary>
        /// whisper.unity commit (package 1.4.0, whisper.cpp 1.7.5).
        /// https://docs.unity3d.com/Manual/upm-git.html (revision after #)
        /// </summary>
        internal const string WhisperUnityCommit = "529a628a915a97799e89e061af9cb7c71407124d";

        /// <summary>Package Manager git URL for whisper.unity, pinned to <see cref="WhisperUnityCommit"/>.</summary>
        internal const string WhisperUnityGitUrl =
            "https://github.com/Macoron/whisper.unity.git?path=/Packages/com.whisper.unity#" + WhisperUnityCommit;

        /// <summary>The whisper.unity repository page.</summary>
        internal const string WhisperUnityRepositoryUrl = "https://github.com/Macoron/whisper.unity";
    }
}
