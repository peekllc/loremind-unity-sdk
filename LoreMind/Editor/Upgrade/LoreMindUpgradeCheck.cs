#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using Peek.LoreMind.Cloud;
using Peek.LoreMind.Core;
using Peek.LoreMind.Voice;

namespace Peek.LoreMind.Editor
{
    /// <summary>
    /// The one-time check that runs after the SDK is updated in a project (and again from
    /// Control Panel > Settings). It fixes what is safe to fix, and lists what the
    /// developer should look at: NPCs with Active Knowledge Tags, a missing API key, a
    /// transport mode that game builds cannot use, and backend URLs that are not allowed.
    /// </summary>
    internal static class LoreMindUpgradeCheck
    {
        internal const string MicrophoneDefine = "LOREMIND_MICROPHONE";

        // The result types are serializable so the window keeps showing them after a
        // script reload (adding a scripting define recompiles scripts).

        /// <summary>One NPC with saved Active Knowledge Tags.</summary>
        [Serializable]
        internal sealed class TaggedNpc
        {
            public string AssetPath;
            public string ObjectName;
            public string[] Tags;
            public bool HasBlankTag => Tags.Any(string.IsNullOrWhiteSpace);
        }

        /// <summary>The transport mode cannot be used by a game build.</summary>
        [Serializable]
        internal sealed class TransportFinding
        {
            public string Message;
            public bool CanSwitchToCustomBackend;
        }

        /// <summary>What the check changed and found.</summary>
        [Serializable]
        internal sealed class Report
        {
            public List<string> Changes = new List<string>();
            public List<TaggedNpc> TaggedNpcs = new List<TaggedNpc>();
            public List<string> UrlProblems = new List<string>();
            public List<string> UnreadableAssets = new List<string>();
            public bool MissingApiKey;
            public bool HasTransportFinding;
            public TransportFinding Transport;

            public bool HasAnything =>
                Changes.Count > 0 || TaggedNpcs.Count > 0 || UrlProblems.Count > 0 ||
                UnreadableAssets.Count > 0 || MissingApiKey || HasTransportFinding;
        }

        /// <summary>Everything the check reads and writes, so tests can supply their own.</summary>
        internal sealed class Context
        {
            public LoreMindProjectSettings Settings;
            public bool HasApiKey;
            public bool WhisperInstalled;
            public string NpcScriptGuid;
            public string[] VoiceScriptGuids;

            /// <summary>Scenes and prefabs: path and text (null when not saved as text).</summary>
            public IEnumerable<KeyValuePair<string, string>> Assets;

            public IList<NamedBuildTarget> Targets;
            public Func<NamedBuildTarget, string> GetDefines;
            public Action<NamedBuildTarget, string> SetDefines;
        }

        #region Run

        /// <summary>
        /// Runs the check: applies the safe fixes, records the version checked, and
        /// returns what changed and what to look at.
        /// </summary>
        internal static Report Run(Context context)
        {
            var report = new Report();
            var settings = context.Settings;
            bool usesVoice = false;

            foreach (var asset in context.Assets ?? Enumerable.Empty<KeyValuePair<string, string>>())
            {
                if (asset.Value == null)
                {
                    report.UnreadableAssets.Add(asset.Key);
                    continue;
                }

                report.TaggedNpcs.AddRange(FindTaggedNpcs(asset.Key, asset.Value, context.NpcScriptGuid));
                if (!usesVoice && UsesAnyScript(asset.Value, context.VoiceScriptGuids))
                    usesVoice = true;
            }

            if (usesVoice && !context.WhisperInstalled)
            {
                int added = 0;
                foreach (var target in context.Targets)
                {
                    string updated = AddDefine(context.GetDefines(target), MicrophoneDefine);
                    if (updated == null) continue;
                    context.SetDefines(target, updated);
                    added++;
                }

                if (added > 0)
                {
                    report.Changes.Add(
                        $"Added the {MicrophoneDefine} scripting define, so the voice components in your scenes " +
                        "and prefabs can still use the microphone without whisper.unity.");
                }
            }

            report.MissingApiKey = !context.HasApiKey;
            report.Transport = CheckTransport(settings.transportMode, settings.customBackendUrl);
            // Unity serializes a null field as an empty object, so presence is kept separately
            report.HasTransportFinding = report.Transport != null;
            report.UrlProblems.AddRange(CheckUrls(settings));

            settings.UpgradeCheckedVersion = LoreMindVersion.Current;
            settings.Save();

            return report;
        }

        /// <summary>
        /// True when the check should run on its own: once per SDK version, and never in
        /// batch mode (command-line builds and test runs).
        /// </summary>
        internal static bool ShouldRunAutomatically(string checkedVersion, string currentVersion, bool batchMode)
        {
            return !batchMode && !string.Equals(checkedVersion ?? "", currentVersion, StringComparison.Ordinal);
        }

        #endregion

        #region Transport and URLs

        /// <summary>
        /// A finding when game builds cannot use the transport mode, otherwise null. The
        /// one-click fix is offered only when a backend URL that a release build accepts
        /// is already set.
        /// </summary>
        internal static TransportFinding CheckTransport(TransportMode mode, string customBackendUrl)
        {
            if (mode != TransportMode.EditorDirect)
                return null;

            bool backendUsable = !string.IsNullOrWhiteSpace(customBackendUrl) &&
                                 LoreMindUrlPolicy.Validate(customBackendUrl, allowLoopbackHttp: false) == null;

            return new TransportFinding
            {
                CanSwitchToCustomBackend = backendUsable,
                Message = backendUsable
                    ? "Transport mode is EditorDirect, which works only in the Editor. Game builds send NPC requests " +
                      "through your backend: switch to CustomBackend to use the backend URL already set."
                    : "Transport mode is EditorDirect, which works only in the Editor. Before you build your game, set " +
                      "your backend URL and switch to CustomBackend in the Control Panel's Project tab (or SetInCode if " +
                      "your code calls LoreMindNPC.SetTransport)."
            };
        }

        /// <summary>The one-click fix: switches to CustomBackend and says what changed.</summary>
        internal static string SwitchToCustomBackend(LoreMindProjectSettings settings)
        {
            Undo.RecordObject(settings, "Switch LoreMind transport to CustomBackend");
            settings.transportMode = TransportMode.CustomBackend;
            settings.Save();
            return "Transport mode set to CustomBackend. NPC requests now go through your backend, in the Editor too.";
        }

        /// <summary>URLs in the settings that are not allowed (one line each).</summary>
        internal static List<string> CheckUrls(LoreMindProjectSettings settings)
        {
            var problems = new List<string>();

            if (settings.transportMode == TransportMode.CustomBackend)
            {
                if (string.IsNullOrWhiteSpace(settings.customBackendUrl))
                {
                    problems.Add("Transport mode is CustomBackend but no backend URL is set.");
                }
                else
                {
                    string problem = LoreMindUrlPolicy.Validate(settings.customBackendUrl, allowLoopbackHttp: true);
                    if (problem != null)
                    {
                        problems.Add(
                            $"Backend URL '{LoreMindUrlPolicy.RedactForLog(settings.customBackendUrl.Trim())}' is not allowed: " +
                            $"{problem} Use https (plain http works only for localhost, in the Editor and Development Builds).");
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(settings.cloudBaseUrl))
            {
                string problem = LoreMindUrlPolicy.Validate(settings.cloudBaseUrl, allowLoopbackHttp: true);
                if (problem != null)
                {
                    problems.Add(
                        $"Base URL '{LoreMindUrlPolicy.RedactForLog(settings.cloudBaseUrl.Trim())}' is ignored: {problem} " +
                        "Use https, or clear it to use LoreMind's default (Control Panel > Settings).");
                }
            }

            return problems;
        }

        #endregion

        #region Scripting defines

        /// <summary>
        /// The define list with <paramref name="define"/> appended, or null when it is
        /// already there.
        /// </summary>
        internal static string AddDefine(string defines, string define)
        {
            var all = (defines ?? "").Split(';').Where(d => !string.IsNullOrWhiteSpace(d)).ToList();
            if (all.Contains(define))
                return null;
            all.Add(define);
            return string.Join(";", all);
        }

        #endregion

        #region Scene and prefab scan

        private static readonly Regex DocumentHeader = new Regex(@"^--- !u!(\d+) &(-?\d+)", RegexOptions.Compiled);
        private static readonly Regex ScriptGuid = new Regex(@"^  m_Script: \{[^}]*guid: ([0-9a-fA-F]{32})", RegexOptions.Compiled);
        private static readonly Regex GameObjectRef = new Regex(@"^  m_GameObject: \{fileID: (-?\d+)", RegexOptions.Compiled);
        private static readonly Regex TagElement = new Regex(@"^_activeKnowledgeTags\.Array\.data\[(\d+)\]$", RegexOptions.Compiled);

        private const string TagsField = "  _activeKnowledgeTags:";

        /// <summary>
        /// True when the scene or prefab text uses one of the scripts (by script GUID).
        /// </summary>
        internal static bool UsesAnyScript(string yaml, IEnumerable<string> scriptGuids)
        {
            if (string.IsNullOrEmpty(yaml) || scriptGuids == null)
                return false;
            return scriptGuids.Any(guid => !string.IsNullOrEmpty(guid) &&
                                           yaml.IndexOf("guid: " + guid, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        /// <summary>
        /// LoreMindNPC components with saved Active Knowledge Tags in one scene or prefab
        /// saved as text: components on the asset's own objects, and prefab instances
        /// whose tags were changed in this asset.
        /// </summary>
        internal static List<TaggedNpc> FindTaggedNpcs(string assetPath, string yaml, string npcScriptGuid)
        {
            var found = new List<TaggedNpc>();
            if (string.IsNullOrEmpty(yaml))
                return found;

            bool mentionsNpc = !string.IsNullOrEmpty(npcScriptGuid) &&
                               yaml.IndexOf("guid: " + npcScriptGuid, StringComparison.OrdinalIgnoreCase) >= 0;
            bool mentionsTagOverride = yaml.IndexOf("_activeKnowledgeTags.Array.", StringComparison.Ordinal) >= 0;
            if (!mentionsNpc && !mentionsTagOverride)
                return found;

            var documents = SplitDocuments(yaml);
            var gameObjectNames = new Dictionary<string, string>();
            foreach (var doc in documents)
            {
                if (doc.ClassId == "1")
                    gameObjectNames[doc.FileId] = ReadField(doc.Lines, "  m_Name:");
            }

            foreach (var doc in documents)
            {
                TaggedNpc npc = null;
                if (doc.ClassId == "114" && mentionsNpc)
                    npc = ReadNpcComponent(doc, npcScriptGuid, gameObjectNames);
                else if (doc.ClassId == "1001" && mentionsTagOverride)
                    npc = ReadPrefabInstanceOverride(doc);

                if (npc == null)
                    continue;

                npc.AssetPath = assetPath;
                found.Add(npc);
            }

            return found;
        }

        private sealed class Document
        {
            public string ClassId;
            public string FileId;
            public readonly List<string> Lines = new List<string>();
        }

        private static List<Document> SplitDocuments(string yaml)
        {
            var documents = new List<Document>();
            Document current = null;
            foreach (string rawLine in yaml.Split('\n'))
            {
                string line = rawLine.TrimEnd('\r');
                var header = DocumentHeader.Match(line);
                if (header.Success)
                {
                    current = new Document { ClassId = header.Groups[1].Value, FileId = header.Groups[2].Value };
                    documents.Add(current);
                    continue;
                }
                current?.Lines.Add(line);
            }
            return documents;
        }

        private static string ReadField(List<string> lines, string prefix)
        {
            foreach (string line in lines)
            {
                if (line.StartsWith(prefix, StringComparison.Ordinal))
                    return Unquote(line.Substring(prefix.Length).Trim());
            }
            return null;
        }

        private static TaggedNpc ReadNpcComponent(Document doc, string npcScriptGuid, Dictionary<string, string> gameObjectNames)
        {
            string guid = null;
            string gameObjectId = null;
            List<string> tags = null;

            for (int i = 0; i < doc.Lines.Count; i++)
            {
                string line = doc.Lines[i];

                var script = ScriptGuid.Match(line);
                if (script.Success)
                {
                    guid = script.Groups[1].Value;
                    continue;
                }

                var gameObject = GameObjectRef.Match(line);
                if (gameObject.Success)
                {
                    gameObjectId = gameObject.Groups[1].Value;
                    continue;
                }

                if (line.StartsWith(TagsField, StringComparison.Ordinal))
                {
                    tags = new List<string>();
                    // "  _activeKnowledgeTags: []" has no elements; otherwise each element is
                    // a following "  - value" line at the same indentation
                    for (int j = i + 1; j < doc.Lines.Count && doc.Lines[j].StartsWith("  -", StringComparison.Ordinal); j++)
                        tags.Add(Unquote(doc.Lines[j].Substring(3).Trim()));
                }
            }

            if (tags == null || tags.Count == 0 || !string.Equals(guid, npcScriptGuid, StringComparison.OrdinalIgnoreCase))
                return null;

            string name = gameObjectId != null && gameObjectNames.TryGetValue(gameObjectId, out string n) ? n : null;
            return new TaggedNpc { ObjectName = string.IsNullOrEmpty(name) ? "(unnamed object)" : name, Tags = tags.ToArray() };
        }

        private static TaggedNpc ReadPrefabInstanceOverride(Document doc)
        {
            var elements = new SortedDictionary<int, string>();
            int? size = null;
            string name = null;

            string propertyPath = null;
            foreach (string line in doc.Lines)
            {
                string trimmed = line.Trim();
                if (trimmed.StartsWith("propertyPath:", StringComparison.Ordinal))
                {
                    propertyPath = Unquote(trimmed.Substring("propertyPath:".Length).Trim());
                    continue;
                }

                if (propertyPath == null || !trimmed.StartsWith("value:", StringComparison.Ordinal))
                    continue;

                string value = Unquote(trimmed.Substring("value:".Length).Trim());
                if (propertyPath == "m_Name")
                {
                    name = value;
                }
                else if (propertyPath == "_activeKnowledgeTags.Array.size" && int.TryParse(value, out int parsedSize))
                {
                    size = parsedSize;
                }
                else
                {
                    var element = TagElement.Match(propertyPath);
                    if (element.Success)
                        elements[int.Parse(element.Groups[1].Value)] = value;
                }
                propertyPath = null;
            }

            if (size == 0 || (elements.Count == 0 && size == null))
                return null;

            var tags = elements.Where(e => size == null || e.Key < size.Value).Select(e => e.Value).ToArray();
            if (tags.Length == 0 && size == null)
                return null;

            return new TaggedNpc
            {
                ObjectName = string.IsNullOrEmpty(name) ? "(prefab instance)" : name,
                Tags = tags
            };
        }

        /// <summary>Reads a YAML scalar as Unity writes it: plain, 'single' or "double" quoted.</summary>
        private static string Unquote(string value)
        {
            if (string.IsNullOrEmpty(value))
                return value ?? "";

            if (value.Length >= 2 && value[0] == '\'' && value[value.Length - 1] == '\'')
                return value.Substring(1, value.Length - 2).Replace("''", "'");

            if (value.Length >= 2 && value[0] == '"' && value[value.Length - 1] == '"')
            {
                var sb = new StringBuilder();
                string inner = value.Substring(1, value.Length - 2);
                for (int i = 0; i < inner.Length; i++)
                {
                    char c = inner[i];
                    if (c == '\\' && i + 1 < inner.Length)
                    {
                        char next = inner[++i];
                        sb.Append(next == 'n' ? '\n' : next == 't' ? '\t' : next);
                    }
                    else
                    {
                        sb.Append(c);
                    }
                }
                return sb.ToString();
            }

            return value;
        }

        #endregion

        #region This project

        /// <summary>The check's inputs for the open project.</summary>
        internal static Context ForThisProject()
        {
            var settings = LoreMindProjectSettings.Instance;
            return new Context
            {
                Settings = settings,
                HasApiKey = !string.IsNullOrWhiteSpace(settings.EditorApiKey) ||
                            !string.IsNullOrWhiteSpace(settings.ServerApiKey),
#if LOREMIND_WHISPER
                WhisperInstalled = true,
#else
                WhisperInstalled = false,
#endif
                NpcScriptGuid = ScriptGuidOf(typeof(LoreMindNPC)),
                VoiceScriptGuids = new[]
                {
                    ScriptGuidOf(typeof(MicrophoneInputHandler)),
                    ScriptGuidOf(typeof(LoreMindVoiceInput)),
                    ScriptGuidOf(typeof(SpeechCaptureController)),
                }.Where(g => g != null).ToArray(),
                Assets = ProjectScenesAndPrefabs(),
                Targets = LoreMindDefineSetup.TargetsToClean()
                    .Where(t => t != NamedBuildTarget.WebGL)
                    .ToList(),
                GetDefines = PlayerSettings.GetScriptingDefineSymbols,
                SetDefines = PlayerSettings.SetScriptingDefineSymbols,
            };
        }

        /// <summary>
        /// True for the SDK's example scenes and prefabs: an older version's copy under
        /// Assets/LoreMind, or the sample imported from Package Manager (Unity copies a
        /// sample to Assets/Samples/&lt;display name&gt;/).
        /// https://docs.unity3d.com/Manual/cus-samples.html
        /// </summary>
        internal static bool IsSdkExample(string path)
        {
            return path.StartsWith("Assets/LoreMind/", StringComparison.Ordinal) ||
                   path.StartsWith("Assets/Samples/LoreMind/", StringComparison.Ordinal);
        }

        internal static string ScriptGuidOf(Type type)
        {
            foreach (string guid in AssetDatabase.FindAssets(type.Name + " t:MonoScript"))
            {
                var script = AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(guid));
                if (script != null && script.GetClass() == type)
                    return guid;
            }
            return null;
        }

        /// <summary>
        /// The project's scenes and prefabs under Assets (not the SDK's own examples, kept
        /// from an older version or imported from the package's samples), read one at a
        /// time. Assets not saved as text are returned with null text.
        /// </summary>
        private static IEnumerable<KeyValuePair<string, string>> ProjectScenesAndPrefabs()
        {
            var guids = AssetDatabase.FindAssets("t:Scene", new[] { "Assets" })
                .Concat(AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
                .Distinct();

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path) || IsSdkExample(path))
                    continue;

                string text;
                try
                {
                    text = File.ReadAllText(path);
                }
                catch (IOException)
                {
                    continue;
                }
                catch (UnauthorizedAccessException)
                {
                    continue;
                }

                yield return new KeyValuePair<string, string>(path, text.StartsWith("%YAML", StringComparison.Ordinal) ? text : null);
            }
        }

        #endregion
    }
}
#endif
