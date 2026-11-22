#if UNITY_EDITOR
using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;
using Peek.LoreMind.Cloud;
using Peek.LoreMind.Cloud.Data;

namespace Peek.LoreMind.Editor
{
    /// <summary>
    /// Static utility class that orchestrates a full lore sync from LoreMind to local .loremind/ files.
    /// Provides a local copy of all lore data for narrative designers and AI-assisted development tools.
    /// </summary>
    public static class LoreMindSync
    {
        /// <summary>
        /// Progress callback for sync operations.
        /// </summary>
        /// <param name="message">Current operation description</param>
        /// <param name="progress">Progress from 0 to 1</param>
        public delegate void SyncProgressCallback(string message, float progress);

        /// <summary>
        /// Result of a sync operation.
        /// </summary>
        public class SyncResult
        {
            public bool success;
            public int mindCount;
            public int documentCount;
            public int tagCount;
            public int locationCount;
            public int relationshipCount;
            public int relationshipTypeCount;
            public string error;
            public DateTime syncedAt;
        }

        /// <summary>
        /// Metadata written to sync-metadata.json.
        /// </summary>
        [Serializable]
        private class SyncMetadata
        {
            public string syncedAt;
            public string apiUrl;
            public int mindCount;
            public int documentCount;
            public int tagCount;
            public int locationCount;
            public int relationshipCount;
            public int relationshipTypeCount;
        }

        // Server-supplied IDs become file names. Only plain IDs are accepted, so an ID
        // like "../../Assets/Editor/x" can never write outside the sync folder.
        // \A and \z anchor the whole string: "$" would also match before a final newline.
        // https://learn.microsoft.com/dotnet/standard/base-types/anchors-in-regular-expressions
        private static readonly Regex SafeIdPattern = new Regex(@"\A[A-Za-z0-9_-]{1,64}\z");

        /// <summary>
        /// Builds "<directory>/<id>.json" for a server-supplied ID, or returns false when
        /// the ID is not a plain identifier or the path would leave the directory.
        /// </summary>
        internal static bool TryGetRecordPath(string directory, string id, out string path)
        {
            path = null;
            if (string.IsNullOrEmpty(directory) || id == null || !SafeIdPattern.IsMatch(id))
                return false;

            string root = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                          + Path.DirectorySeparatorChar;
            string candidate = Path.GetFullPath(Path.Combine(root, id + ".json"));
            if (!candidate.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                return false;

            path = candidate;
            return true;
        }

        private static void WriteRecord(string directory, string id, string json, string kind)
        {
            if (TryGetRecordPath(directory, id, out string path))
            {
                File.WriteAllText(path, json);
            }
            else
            {
                Debug.LogWarning($"[LoreMind Sync] Skipped a {kind} with an unexpected ID ({LoreMindHttpErrors.TruncateForLog(id, 80)}).");
            }
        }

        /// <summary>
        /// Gets the .loremind/ directory path at the project root.
        /// </summary>
        public static string GetSyncDirectory()
        {
            // Application.dataPath is Assets/, go up one level for project root
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            return Path.Combine(projectRoot, ".loremind");
        }

        /// <summary>
        /// Reads the last sync timestamp from sync-metadata.json, or null if never synced.
        /// </summary>
        public static DateTime? GetLastSyncTime()
        {
            string metadataPath = Path.Combine(GetSyncDirectory(), "sync-metadata.json");
            if (!File.Exists(metadataPath))
                return null;

            try
            {
                string json = File.ReadAllText(metadataPath);
                var metadata = JsonUtility.FromJson<SyncMetadata>(json);
                if (DateTime.TryParse(metadata?.syncedAt, out DateTime result))
                    return result;
            }
            catch
            {
                // Corrupted metadata file
            }

            return null;
        }

        /// <summary>
        /// Performs a full lore sync from LoreMind to local .loremind/ files.
        /// </summary>
        /// <param name="client">Configured EditorApiClient</param>
        /// <param name="onProgress">Optional progress callback</param>
        /// <returns>Sync result with counts and status</returns>
        public static async Task<SyncResult> SyncAsync(EditorApiClient client, SyncProgressCallback onProgress = null)
        {
            var result = new SyncResult { syncedAt = DateTime.UtcNow };

            try
            {
                string syncDir = GetSyncDirectory();
                string docsDir = Path.Combine(syncDir, "documents");
                string mindsDir = Path.Combine(syncDir, "entity-minds");

                // Create directories
                Directory.CreateDirectory(syncDir);
                Directory.CreateDirectory(docsDir);
                Directory.CreateDirectory(mindsDir);

                // 1. Fetch Entity Minds
                onProgress?.Invoke("Fetching entity minds...", 0.05f);
                var minds = await client.FetchEntityMindsAsync();
                result.mindCount = minds.Length;

                string mindsJson = JsonHelper.ToJsonArray(minds);
                File.WriteAllText(Path.Combine(syncDir, "entity-minds.json"), mindsJson);

                // Write individual mind files
                foreach (var mind in minds)
                {
                    string mindJson = JsonUtility.ToJson(mind, true);
                    WriteRecord(mindsDir, mind.id, mindJson, "entity mind");
                }

                // 2. Fetch Tags
                onProgress?.Invoke("Fetching tags...", 0.15f);
                var tags = await client.FetchTagsAsync();
                result.tagCount = tags.Length;

                string tagsJson = JsonHelper.ToJsonArray(tags);
                File.WriteAllText(Path.Combine(syncDir, "tags.json"), tagsJson);

                // 3. Fetch Locations
                onProgress?.Invoke("Fetching locations...", 0.25f);
                var locations = await client.FetchLocationsAsync();
                result.locationCount = locations.Length;

                string locationsJson = JsonHelper.ToJsonArray(locations);
                File.WriteAllText(Path.Combine(syncDir, "locations.json"), locationsJson);

                // 4. Fetch Relationships
                onProgress?.Invoke("Fetching relationships...", 0.35f);
                var relationships = await client.FetchRelationshipsAsync();
                result.relationshipCount = relationships.Length;

                string relationshipsJson = JsonHelper.ToJsonArray(relationships);
                File.WriteAllText(Path.Combine(syncDir, "relationships.json"), relationshipsJson);

                // 5. Fetch Relationship Types
                onProgress?.Invoke("Fetching relationship types...", 0.40f);
                var relationshipTypes = await client.FetchRelationshipTypesAsync();
                result.relationshipTypeCount = relationshipTypes.Length;

                string typesJson = JsonHelper.ToJsonArray(relationshipTypes);
                File.WriteAllText(Path.Combine(syncDir, "relationship-types.json"), typesJson);

                // 6. Fetch Documents via bulk export (full content + chunks in one query per page)
                onProgress?.Invoke("Fetching documents...", 0.45f);
                var allDocuments = new System.Collections.Generic.List<LoreDocumentInfo>();
                int offset = 0;
                const int pageSize = 50;
                bool hasMore = true;

                while (hasMore)
                {
                    var docsResponse = await client.ExportDocumentsAsync(limit: pageSize, offset: offset);
                    int received = docsResponse?.documents?.Length ?? 0;
                    if (received > 0)
                    {
                        allDocuments.AddRange(docsResponse.documents);
                    }
                    // Advance by what actually arrived (the server may cap the page size),
                    // and stop on an empty page so a wrong hasMore cannot loop forever
                    hasMore = received > 0 && (docsResponse?.pagination?.hasMore ?? false);
                    offset += received;

                    float docProgress = 0.45f + (0.50f * Math.Min(1f, (float)allDocuments.Count / Math.Max(1, docsResponse?.pagination?.total ?? 1)));
                    onProgress?.Invoke($"Fetching documents... ({allDocuments.Count}/{docsResponse?.pagination?.total ?? 0})", docProgress);
                }

                result.documentCount = allDocuments.Count;

                // Write document list (summary without chunks for quick reference)
                string docsListJson = JsonHelper.ToJsonArray(allDocuments.ToArray());
                File.WriteAllText(Path.Combine(syncDir, "documents.json"), docsListJson);

                // Write individual document files (already have full content + chunks from export)
                for (int i = 0; i < allDocuments.Count; i++)
                {
                    var doc = allDocuments[i];
                    string docJson = JsonUtility.ToJson(doc, true);
                    WriteRecord(docsDir, doc.id, docJson, "document");
                }

                // 8. Fetch Project Settings
                onProgress?.Invoke("Fetching project settings...", 0.96f);
                var projectSettings = await client.FetchProjectSettingsAsync();
                if (projectSettings != null)
                {
                    string settingsJson = JsonUtility.ToJson(projectSettings, true);
                    File.WriteAllText(Path.Combine(syncDir, "project-settings.json"), settingsJson);
                }

                // 9. Generate Knowledge Graph (computed locally from synced data)
                onProgress?.Invoke("Generating knowledge graph...", 0.97f);
                GenerateKnowledgeGraph(syncDir, minds, allDocuments.ToArray(), tags);

                // 10. Write sync metadata
                onProgress?.Invoke("Writing metadata...", 0.98f);
                var metadata = new SyncMetadata
                {
                    syncedAt = result.syncedAt.ToString("O"),
                    apiUrl = client.BuildMindsUrl().Replace("/lore/minds", ""),
                    mindCount = result.mindCount,
                    documentCount = result.documentCount,
                    tagCount = result.tagCount,
                    locationCount = result.locationCount,
                    relationshipCount = result.relationshipCount,
                    relationshipTypeCount = result.relationshipTypeCount,
                };
                string metadataJson = JsonUtility.ToJson(metadata, true);
                File.WriteAllText(Path.Combine(syncDir, "sync-metadata.json"), metadataJson);

                result.success = true;
                onProgress?.Invoke("Sync complete!", 1f);
            }
            catch (Exception ex)
            {
                result.success = false;
                result.error = ex.Message;
                Debug.LogError($"[LoreMind Sync] Failed: {ex.Message}");
            }

            return result;
        }

        /// <summary>
        /// Generates a knowledge graph that pre-resolves which documents each entity mind
        /// can access based on tag overlap. Saves as knowledge-graph.json.
        /// </summary>
        private static void GenerateKnowledgeGraph(
            string syncDir,
            EntityMindInfo[] minds,
            LoreDocumentInfo[] documents,
            LoreTagInfo[] tags)
        {
            // Build tag name → document list mapping
            var docsByTag = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<string>>();
            foreach (var doc in documents)
            {
                if (doc.tags == null) continue;
                foreach (var tag in doc.tags)
                {
                    if (string.IsNullOrEmpty(tag.name)) continue;
                    if (!docsByTag.ContainsKey(tag.name))
                    {
                        docsByTag[tag.name] = new System.Collections.Generic.List<string>();
                    }
                    docsByTag[tag.name].Add(doc.name ?? doc.id);
                }
            }

            // Build the graph using serializable structures
            var entries = new System.Collections.Generic.List<KnowledgeGraphEntry>();
            foreach (var mind in minds)
            {
                var mindTags = mind.knowledgeTags ?? Array.Empty<string>();
                var tagEntries = new System.Collections.Generic.List<KnowledgeGraphTagEntry>();
                var uniqueDocs = new System.Collections.Generic.HashSet<string>();

                foreach (string tagName in mindTags)
                {
                    var docNames = Array.Empty<string>();
                    if (docsByTag.TryGetValue(tagName, out var docs))
                    {
                        docNames = docs.ToArray();
                        foreach (var d in docNames) uniqueDocs.Add(d);
                    }
                    tagEntries.Add(new KnowledgeGraphTagEntry
                    {
                        tag = tagName,
                        documents = docNames,
                    });
                }

                entries.Add(new KnowledgeGraphEntry
                {
                    entityName = mind.entityName,
                    entityId = mind.id,
                    knowledgeTags = mindTags,
                    totalAccessibleDocuments = uniqueDocs.Count,
                    accessibleDocumentsByTag = tagEntries.ToArray(),
                });
            }

            var wrapper = new KnowledgeGraphWrapper { entries = entries.ToArray() };
            string json = JsonUtility.ToJson(wrapper, true);

            // Unwrap: extract array from {"entries":[...]}
            int start = json.IndexOf('[');
            int end = json.LastIndexOf(']');
            if (start >= 0 && end > start)
            {
                json = json.Substring(start, end - start + 1);
            }

            File.WriteAllText(Path.Combine(syncDir, "knowledge-graph.json"), json);
        }

        [Serializable]
        private class KnowledgeGraphWrapper
        {
            public KnowledgeGraphEntry[] entries;
        }

        [Serializable]
        private class KnowledgeGraphEntry
        {
            public string entityName;
            public string entityId;
            public string[] knowledgeTags;
            public int totalAccessibleDocuments;
            public KnowledgeGraphTagEntry[] accessibleDocumentsByTag;
        }

        [Serializable]
        private class KnowledgeGraphTagEntry
        {
            public string tag;
            public string[] documents;
        }
    }

    /// <summary>
    /// Helper for serializing arrays to JSON (JsonUtility doesn't support top-level arrays).
    /// </summary>
    internal static class JsonHelper
    {
        [Serializable]
        private class Wrapper<T>
        {
            public T[] items;
        }

        public static string ToJsonArray<T>(T[] array)
        {
            var wrapper = new Wrapper<T> { items = array };
            string json = JsonUtility.ToJson(wrapper, true);
            // Unwrap: extract just the array from {"items":[...]}
            // Find the first [ and last ] to extract the array
            int start = json.IndexOf('[');
            int end = json.LastIndexOf(']');
            if (start >= 0 && end > start)
            {
                return json.Substring(start, end - start + 1);
            }
            return "[]";
        }
    }
}
#endif
