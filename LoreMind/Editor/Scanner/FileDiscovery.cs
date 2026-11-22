#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Peek.LoreMind.Editor.Scanner
{
    /// <summary>
    /// Represents a file discovered for lore scanning.
    /// Uses fields (not auto-properties) so Unity can serialize across domain reloads.
    /// </summary>
    [System.Serializable]
    public class DiscoveredFile
    {
        public string Filename;
        public string RelativePath;
        public string FullPath;
        public string Format;
        public long SizeBytes;
        public string ContentHash;
        public bool Selected;

        /// <summary>True if this file was added from outside the Unity project.</summary>
        public bool IsExternal;

        /// <summary>Human-readable category for display (e.g., "Dialogue", "Data", "Document").</summary>
        public string Category;
    }

    /// <summary>
    /// Discovers and filters project files that may contain lore content.
    /// Pure logic — no Unity Editor API dependencies for testability.
    /// </summary>
    public static class FileDiscovery
    {
        /// <summary>
        /// File extensions that may contain lore content, grouped by category.
        /// The scanner discovers these — AI determines what's actually lore.
        /// </summary>
        public static readonly string[] DiscoverableExtensions = new[]
        {
            // Documents
            ".txt", ".md", ".markdown",
            ".html",                       // Twine compiled output, wiki exports

            // Narrative scripting
            ".ink",                        // Ink (Inkle)
            ".yarn",                       // Yarn Spinner
            ".tw", ".twee",               // Twine
            ".rpy",                        // Ren'Py scripts

            // Data formats
            ".json",                       // JSON data (articy:draft exports, custom)
            ".csv",                        // Comma-separated values
            ".tsv",                        // Tab-separated values
            ".xml",                        // XML data (articy:draft, custom configs)
            ".yaml", ".yml",              // YAML data
            ".toml",                       // TOML config/data

            // Unity serialized YAML
            ".asset",                      // Unity ScriptableObjects
            ".playable",                   // Unity Timeline assets
            ".prefab",                     // Unity Prefabs
            ".unity",                      // Unity Scenes

            // Source code (opt-in — may contain dialogue strings)
            ".cs",                         // C# scripts
            ".gd",                         // GDScript

            // Godot engine
            ".tres",                       // Godot resource files
            ".tscn",                       // Godot scene files
            ".dtl",                        // Godot Dialogic timelines

            // Localization
            ".po",                         // GNU gettext
            ".strings",                    // Apple localization
            ".resx",                       // .NET XML resources
            ".xliff",                      // XLIFF localization standard
        };

        /// <summary>
        /// Maps file extensions to human-readable categories.
        /// </summary>
        public static string GetFileCategory(string extension)
        {
            switch (extension?.ToLowerInvariant())
            {
                case ".ink":
                case ".yarn":
                case ".tw":
                case ".twee":
                case ".rpy":
                case ".dtl":
                    return "Dialogue";
                case ".json":
                case ".csv":
                case ".tsv":
                case ".xml":
                case ".yaml":
                case ".yml":
                case ".toml":
                    return "Data";
                case ".asset":
                case ".playable":
                case ".prefab":
                case ".unity":
                    return "Unity Asset";
                case ".tres":
                case ".tscn":
                    return "Godot Resource";
                case ".txt":
                case ".md":
                case ".markdown":
                case ".html":
                    return "Document";
                case ".cs":
                case ".gd":
                    return "Script";
                case ".po":
                case ".strings":
                case ".resx":
                case ".xliff":
                    return "Localization";
                default:
                    return "File";
            }
        }

        /// <summary>
        /// Default paths to exclude from scanning.
        /// These are directories that almost never contain game lore.
        /// </summary>
        public static readonly string[] DefaultExcludedPaths = new[]
        {
            "Assets/LoreMind",            // Our own SDK
            "Assets/Plugins",             // Third-party plugins
            "Assets/TextMesh Pro",        // TMP assets
            "Assets/Editor",              // Editor-only scripts
            "Assets/Settings",            // Unity project settings (URP, volumes, etc.)
            "Assets/Samples",             // Unity sample content
            "Packages/",                  // UPM packages
        };

        /// <summary>
        /// Filename patterns that indicate Unity system files, not game lore.
        /// Matched case-insensitively against the filename.
        /// </summary>
        public static readonly string[] ExcludedFilenamePatterns = new[]
        {
            "Renderer.asset",             // URP/HDRP renderer assets
            "RendererFeature.asset",
            "VolumeProfile.asset",        // Post-processing volume profiles
            "Readme.asset",               // Unity sample readmes
            "RenderPipelineAsset.asset",
            "GlobalSettings.asset",
        };

        /// <summary>
        /// Exact file names that hold keys or account settings, never lore.
        /// </summary>
        public static readonly string[] SensitiveFileNames = new[]
        {
            "google-services.json",          // Firebase Android config
            "GoogleService-Info.plist",      // Firebase iOS config
            "PhotonServerSettings.asset",    // Photon app IDs
            "PlayFabSharedSettings.asset",   // PlayFab title and developer secret key
            "FacebookSettings.asset",        // Facebook app ID and client token
            "LoreMindProjectSettings.asset", // LoreMind's own settings
        };

        /// <summary>
        /// File-name prefixes for environment and app-settings files.
        /// </summary>
        public static readonly string[] SensitiveFileNamePrefixes = new[]
        {
            ".env",
            "appsettings",
        };

        /// <summary>
        /// Words that mark a configuration file (.json, .yaml, .xml, .asset ...) as holding
        /// secrets. Documents such as "The Secret Garden.md" are not affected.
        /// </summary>
        public static readonly string[] SensitiveConfigFileWords = new[]
        {
            "secret", "credential", "password", "passwd",
            "apikey", "api_key", "api-key",
            "privatekey", "private_key", "private-key",
            "serviceaccount", "service_account", "service-account",
            "keystore",
        };

        private static readonly HashSet<string> ConfigExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".json", ".yaml", ".yml", ".toml", ".xml", ".asset", ".plist", ".ini", ".cfg", ".config", ".properties",
        };

        /// <summary>
        /// True for files that usually hold keys or account settings. The Scanner never
        /// discovers them, whatever the exclusion settings say.
        /// </summary>
        public static bool IsSensitiveFile(string filename)
        {
            if (string.IsNullOrEmpty(filename))
                return false;

            foreach (var name in SensitiveFileNames)
            {
                if (string.Equals(filename, name, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            foreach (var prefix in SensitiveFileNamePrefixes)
            {
                if (filename.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            if (ConfigExtensions.Contains(Path.GetExtension(filename)))
            {
                string lower = filename.ToLowerInvariant();
                foreach (var word in SensitiveConfigFileWords)
                {
                    if (lower.Contains(word))
                        return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Discovers files in the given search root that match discoverable extensions.
        /// </summary>
        /// <param name="searchRoot">Root directory to search (typically the Unity project Assets folder)</param>
        /// <param name="excludedPaths">Relative path prefixes to exclude (forward-slash separated, relative to project root)</param>
        /// <param name="includeCS">Whether to include source code files (.cs, .gd) in the results</param>
        /// <returns>List of discovered files sorted by relative path</returns>
        public static List<DiscoveredFile> DiscoverFiles(string searchRoot, string[] excludedPaths, bool includeCS)
        {
            return DiscoverFiles(searchRoot, excludedPaths, includeCS, out _);
        }

        /// <summary>
        /// Discovers files in the given search root that match discoverable extensions.
        /// </summary>
        /// <param name="searchRoot">Root directory to search (typically the Unity project Assets folder)</param>
        /// <param name="excludedPaths">Relative path prefixes to exclude (forward-slash separated, relative to project root)</param>
        /// <param name="includeCS">Whether to include source code files (.cs, .gd) in the results</param>
        /// <param name="skippedSensitive">How many files were left out because their names suggest secrets</param>
        /// <returns>List of discovered files sorted by relative path</returns>
        public static List<DiscoveredFile> DiscoverFiles(string searchRoot, string[] excludedPaths, bool includeCS,
            out int skippedSensitive)
        {
            var results = new List<DiscoveredFile>();
            skippedSensitive = 0;

            if (!Directory.Exists(searchRoot))
                return results;

            // Normalize searchRoot to get the project root (parent of Assets)
            string projectRoot = searchRoot;
            if (searchRoot.EndsWith("Assets", StringComparison.OrdinalIgnoreCase) ||
                searchRoot.EndsWith("Assets/", StringComparison.OrdinalIgnoreCase) ||
                searchRoot.EndsWith("Assets\\", StringComparison.OrdinalIgnoreCase))
            {
                projectRoot = Path.GetDirectoryName(searchRoot);
            }

            // Walks the folders itself instead of Directory.GetFiles(AllDirectories),
            // so symbolic links and junctions are never followed out of the project.
            IEnumerable<string> allFiles = EnumerateFilesSkippingLinks(searchRoot);

            var extensionSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var ext in DiscoverableExtensions)
            {
                if (!includeCS && (ext == ".cs" || ext == ".gd"))
                    continue;
                extensionSet.Add(ext);
            }

            foreach (var filePath in allFiles)
            {
                string ext = Path.GetExtension(filePath);
                if (string.IsNullOrEmpty(ext) || !extensionSet.Contains(ext))
                    continue;

                string filename = Path.GetFileName(filePath);

                // Skip Unity system files by filename pattern
                if (IsExcludedFilename(filename))
                    continue;

                // Never offer files that usually hold keys or account settings
                if (IsSensitiveFile(filename))
                {
                    skippedSensitive++;
                    continue;
                }

                // Compute relative path using forward slashes for consistent exclusion matching
                string relativePath = GetRelativePath(projectRoot, filePath);

                if (IsExcluded(relativePath, excludedPaths))
                    continue;

                var fileInfo = new FileInfo(filePath);

                results.Add(new DiscoveredFile
                {
                    Filename = filename,
                    RelativePath = relativePath,
                    FullPath = filePath,
                    Format = ext.TrimStart('.').ToLowerInvariant(),
                    SizeBytes = fileInfo.Length,
                    Category = GetFileCategory(ext),
                    IsExternal = false,
                    Selected = false
                });
            }

            results.Sort((a, b) => string.Compare(a.RelativePath, b.RelativePath, StringComparison.OrdinalIgnoreCase));
            return results;
        }

        /// <summary>
        /// Creates a DiscoveredFile from an external file path (outside the Unity project).
        /// </summary>
        public static DiscoveredFile CreateExternalFile(string fullPath)
        {
            if (!File.Exists(fullPath))
                return null;

            var fileInfo = new FileInfo(fullPath);
            string ext = fileInfo.Extension;

            return new DiscoveredFile
            {
                Filename = fileInfo.Name,
                RelativePath = "[External] " + fileInfo.Name,
                FullPath = fullPath,
                Format = ext.TrimStart('.').ToLowerInvariant(),
                SizeBytes = fileInfo.Length,
                Category = GetFileCategory(ext),
                IsExternal = true,
                Selected = true
            };
        }

        /// <summary>
        /// Computes SHA-256 content hash for a file.
        /// </summary>
        public static string ComputeContentHash(string filePath)
        {
            using (var sha256 = SHA256.Create())
            using (var stream = File.OpenRead(filePath))
            {
                byte[] hashBytes = sha256.ComputeHash(stream);
                return BitConverter.ToString(hashBytes).Replace("-", "").ToLowerInvariant();
            }
        }

        /// <summary>
        /// Computes content hashes for all files in the list, populating the ContentHash property.
        /// </summary>
        public static void ComputeAllHashes(List<DiscoveredFile> files)
        {
            foreach (var file in files)
            {
                if (File.Exists(file.FullPath))
                {
                    file.ContentHash = ComputeContentHash(file.FullPath);
                }
            }
        }

        /// <summary>
        /// Lists every file under <paramref name="root"/> without following symbolic
        /// links or junctions (FileAttributes.ReparsePoint), so a link inside Assets
        /// can never pull files from elsewhere on the disk into a scan.
        /// Folders that cannot be read are skipped.
        /// https://learn.microsoft.com/dotnet/api/system.io.fileattributes
        /// </summary>
        internal static IEnumerable<string> EnumerateFilesSkippingLinks(string root)
        {
            var pending = new Stack<string>();
            pending.Push(root);

            while (pending.Count > 0)
            {
                string directory = pending.Pop();
                string[] files;
                string[] subdirectories;
                try
                {
                    files = Directory.GetFiles(directory);
                    subdirectories = Directory.GetDirectories(directory);
                }
                catch (UnauthorizedAccessException)
                {
                    continue;
                }
                catch (IOException)
                {
                    continue;
                }

                foreach (var file in files)
                {
                    if (!IsLink(file))
                        yield return file;
                }

                foreach (var subdirectory in subdirectories)
                {
                    if (!IsLink(subdirectory))
                        pending.Push(subdirectory);
                }
            }
        }

        private static bool IsLink(string path)
        {
            try
            {
                return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
            }
            catch (IOException)
            {
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                return true;
            }
        }

        /// <summary>A file whose content looks like it contains a secret.</summary>
        public sealed class SecretFinding
        {
            public DiscoveredFile File;
            public string Kind;
        }

        private static readonly KeyValuePair<string, Regex>[] SecretPatterns = new[]
        {
            new KeyValuePair<string, Regex>("LoreMind API key", new Regex(@"\bsk_(server|editor)_[A-Za-z0-9]{8,}")),
            // PEM private keys (RSA, EC, OpenSSH, PKCS#8) and PGP private key blocks
            new KeyValuePair<string, Regex>("private key", new Regex(@"-----BEGIN [A-Z ]*PRIVATE KEY( BLOCK)?-----")),
            new KeyValuePair<string, Regex>("service account key", new Regex("\"private_key\"\\s*:")),
            // AKIA = long-term access key, ASIA = temporary (STS) access key
            // https://docs.aws.amazon.com/IAM/latest/UserGuide/reference_identifiers.html
            new KeyValuePair<string, Regex>("AWS access key", new Regex(@"\b(AKIA|ASIA)[0-9A-Z]{16}\b")),
            new KeyValuePair<string, Regex>("Google API key", new Regex(@"\bAIza[0-9A-Za-z_\-]{35}")),
            // Classic tokens (ghp_, gho_, ...) and fine-grained personal access tokens (github_pat_)
            // https://docs.github.com/authentication/keeping-your-account-and-data-secure/about-authentication-to-github#githubs-token-formats
            new KeyValuePair<string, Regex>("GitHub token", new Regex(@"\b(gh[pousr]_[A-Za-z0-9]{36,}|github_pat_[A-Za-z0-9_]{22,})")),
            new KeyValuePair<string, Regex>("Slack token", new Regex(@"\bxox[abprs]-[A-Za-z0-9-]{10,}")),
            // Secret and restricted keys, live and test mode
            // https://docs.stripe.com/keys
            new KeyValuePair<string, Regex>("Stripe secret key", new Regex(@"\b(sk|rk)_(live|test)_[A-Za-z0-9]{16,}")),
            new KeyValuePair<string, Regex>("AI provider API key", new Regex(@"\bsk-[A-Za-z0-9_\-]{20,}")),
        };

        /// <summary>
        /// Characters carried from one chunk into the next, so a key that straddles a
        /// chunk boundary is still matched. Longer than any key prefix a pattern needs
        /// (the longest, a GitHub fine-grained token, needs 33 characters).
        /// </summary>
        internal const int SecretScanOverlapChars = 200;

        /// <summary>Characters read per chunk when scanning a file.</summary>
        internal const int SecretScanChunkChars = 64 * 1024;

        /// <summary>
        /// Looks for things that look like keys in the files about to be uploaded
        /// (a quick check, not a guarantee). The whole file is read in chunks, because
        /// the whole file is uploaded. Files whose names suggest secrets are reported
        /// too. Safe to call off the main thread.
        /// </summary>
        /// <param name="files">The files about to be uploaded</param>
        /// <param name="maxBytesPerFile">
        /// Bytes to read per file; 0 or less (the default) reads the whole file.
        /// </param>
        public static List<SecretFinding> FindLikelySecrets(IEnumerable<DiscoveredFile> files, int maxBytesPerFile = 0)
        {
            var findings = new List<SecretFinding>();
            if (files == null)
                return findings;

            foreach (var file in files)
            {
                if (file == null)
                    continue;

                if (IsSensitiveFile(file.Filename))
                {
                    findings.Add(new SecretFinding { File = file, Kind = "file name suggests secrets" });
                    continue;
                }

                string kind = FindSecretKind(file.FullPath, SecretScanChunkChars, maxBytesPerFile);
                if (kind != null)
                    findings.Add(new SecretFinding { File = file, Kind = kind });
            }

            return findings;
        }

        /// <summary>
        /// The kind of the first likely secret in the file at <paramref name="path"/>, or
        /// null when none is found or the file cannot be read. Text is decoded as UTF-8
        /// unless the file starts with a byte order mark (UTF-16 LE/BE, UTF-32), which
        /// <see cref="StreamReader"/> detects.
        /// https://learn.microsoft.com/dotnet/api/system.io.streamreader.-ctor#system-io-streamreader-ctor(system-io-stream-system-text-encoding-system-boolean-system-int32)
        /// </summary>
        internal static string FindSecretKind(string path, int chunkChars = SecretScanChunkChars, long maxBytes = 0)
        {
            try
            {
                using (var stream = File.OpenRead(path))
                using (var reader = new StreamReader(stream, new System.Text.UTF8Encoding(false),
                           detectEncodingFromByteOrderMarks: true, bufferSize: 16 * 1024))
                {
                    var buffer = new char[Math.Max(1, chunkChars)];
                    string carry = "";
                    int read;
                    while ((read = reader.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        string window = carry + new string(buffer, 0, read);
                        foreach (var pattern in SecretPatterns)
                        {
                            if (pattern.Value.IsMatch(window))
                                return pattern.Key;
                        }

                        carry = window.Length > SecretScanOverlapChars
                            ? window.Substring(window.Length - SecretScanOverlapChars)
                            : window;

                        if (maxBytes > 0 && stream.Position >= maxBytes)
                            break;
                    }
                }
            }
            catch (IOException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }

            return null;
        }

        /// <summary>
        /// Gets a forward-slash relative path from a root directory.
        /// </summary>
        internal static string GetRelativePath(string rootDir, string fullPath)
        {
            // Normalize both to forward slashes
            string normalizedRoot = rootDir.Replace('\\', '/').TrimEnd('/') + "/";
            string normalizedPath = fullPath.Replace('\\', '/');

            if (normalizedPath.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase))
            {
                return normalizedPath.Substring(normalizedRoot.Length);
            }

            return normalizedPath;
        }

        private static bool IsExcluded(string relativePath, string[] excludedPaths)
        {
            if (excludedPaths == null) return false;

            foreach (var excluded in excludedPaths)
            {
                if (string.IsNullOrEmpty(excluded)) continue;

                // Normalize excluded path to forward slashes
                string normalizedExcluded = excluded.Replace('\\', '/');

                if (relativePath.StartsWith(normalizedExcluded, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        private static bool IsExcludedFilename(string filename)
        {
            foreach (var pattern in ExcludedFilenamePatterns)
            {
                if (filename.EndsWith(pattern, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }
    }
}
#endif
