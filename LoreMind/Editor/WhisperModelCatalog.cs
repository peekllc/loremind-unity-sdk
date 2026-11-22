#if UNITY_EDITOR
using System;
using System.IO;
using System.Security.Cryptography;

namespace Peek.LoreMind.Editor
{
    /// <summary>
    /// The Whisper models the Control Panel can download, pinned to one revision of
    /// the ggerganov/whisper.cpp Hugging Face repository and checked by size and
    /// SHA-256 before they are used. A file that does not match is deleted, so a
    /// changed or corrupted model never lands in StreamingAssets (and in builds).
    /// </summary>
    internal static class WhisperModelCatalog
    {
        /// <summary>The Hugging Face commit every model is downloaded from.</summary>
        internal const string PinnedRevision = "5359861c739e955e79d9a303bcbc70fb988958b1";

        /// <summary>The repository page listing the pinned files, for manual downloads.</summary>
        internal const string ManualDownloadUrl =
            "https://huggingface.co/ggerganov/whisper.cpp/tree/" + PinnedRevision;

        /// <summary>One downloadable model.</summary>
        internal sealed class Model
        {
            public readonly string Name;
            public readonly string File;
            public readonly long Size;
            public readonly string Sha256;
            public readonly string Description;

            public Model(string name, string file, long size, string sha256, string description)
            {
                Name = name;
                File = file;
                Size = size;
                Sha256 = sha256;
                Description = description;
            }

            /// <summary>Download URL at the pinned revision.</summary>
            public string Url => $"https://huggingface.co/ggerganov/whisper.cpp/resolve/{PinnedRevision}/{File}";
        }

        internal static readonly Model[] Models =
        {
            new Model("Tiny (Fastest)", "ggml-tiny.bin", 77_691_713L,
                "be07e048e1e599ad46341c8d2a135645097a538221678b7acdd1b1919c6e1b21",
                "74 MB - Fastest, lower accuracy"),
            new Model("Base (Recommended)", "ggml-base.bin", 147_951_465L,
                "60ed5bc3dd14eea856493d334349b405782ddcaf0028d4b5df4088345fba2efe",
                "141 MB - Good balance of speed and accuracy"),
            new Model("Small (Better)", "ggml-small.bin", 487_601_967L,
                "1be3a9b2063867b937e64e2ec7483364a79917e157fa98c5d94b5c1fffea987b",
                "465 MB - Better accuracy, slower"),
        };

        /// <summary>
        /// Checks a downloaded file against the expected size and SHA-256.
        /// Reads the whole file, so call it off the main thread for large models.
        /// </summary>
        /// <returns>Null when the file matches, otherwise what is wrong</returns>
        internal static string Verify(string path, long expectedSize, string expectedSha256)
        {
            if (!System.IO.File.Exists(path))
                return "the downloaded file is missing.";

            long size = new FileInfo(path).Length;
            if (size != expectedSize)
                return $"the file is {size:N0} bytes, expected {expectedSize:N0}.";

            string hash = ComputeSha256(path);
            if (!string.Equals(hash, expectedSha256, StringComparison.OrdinalIgnoreCase))
                return $"the SHA-256 is {hash}, expected {expectedSha256}.";

            return null;
        }

        /// <summary>Lower-case hex SHA-256 of a file.</summary>
        internal static string ComputeSha256(string path)
        {
            using (var sha256 = SHA256.Create())
            using (var stream = System.IO.File.OpenRead(path))
            {
                byte[] hash = sha256.ComputeHash(stream);
                return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
            }
        }
    }
}
#endif
