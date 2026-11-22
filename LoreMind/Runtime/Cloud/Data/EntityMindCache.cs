using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Peek.LoreMind.Core;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Peek.LoreMind.Cloud.Data
{
    /// <summary>
    /// Persistent cache for Entity Mind data from the cloud.
    /// Survives recompiles, scene changes, and Unity restarts.
    /// Only refreshes when explicitly requested.
    /// </summary>
    public class EntityMindCache : ScriptableObject
    {
        #region Serialized Data

        [SerializeField]
        private long _lastSyncedAtTicks;

        [SerializeField]
        private List<EntityMindInfo> _minds = new List<EntityMindInfo>();

        #endregion

        #region Singleton

        private static EntityMindCache _instance;

        /// <summary>
        /// Singleton instance. Automatically loads existing cache or creates new asset if missing.
        /// </summary>
        public static EntityMindCache Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = LoadOrCreateCache();
                }
                return _instance;
            }
        }

        #endregion

        #region Public Properties

        /// <summary>
        /// When the cache was last synced with the cloud.
        /// </summary>
        public DateTime LastSyncedAt => _lastSyncedAtTicks > 0
            ? new DateTime(_lastSyncedAtTicks)
            : DateTime.MinValue;

        /// <summary>
        /// Number of cached Entity Minds.
        /// </summary>
        public int Count => _minds?.Count ?? 0;

        /// <summary>
        /// True if cache has data.
        /// </summary>
        public bool HasData => _minds != null && _minds.Count > 0;

        #endregion

        #region Public Methods

        /// <summary>
        /// Get all cached Entity Minds.
        /// </summary>
        public List<EntityMindInfo> GetAll()
        {
            return _minds != null ? new List<EntityMindInfo>(_minds) : new List<EntityMindInfo>();
        }

        /// <summary>
        /// Get a specific Entity Mind by ID.
        /// </summary>
        public EntityMindInfo GetById(string id)
        {
            if (string.IsNullOrEmpty(id) || _minds == null)
                return null;

            return _minds.FirstOrDefault(m => m.id == id);
        }

        /// <summary>
        /// Check if cache needs refresh (empty).
        /// </summary>
        public bool NeedsRefresh()
        {
            return _minds == null || _minds.Count == 0;
        }

        /// <summary>
        /// Update the cache with new data from the cloud.
        /// </summary>
        public void UpdateCache(EntityMindInfo[] newMinds)
        {
            _lastSyncedAtTicks = DateTime.Now.Ticks;
            _minds = newMinds != null ? new List<EntityMindInfo>(newMinds) : new List<EntityMindInfo>();

#if UNITY_EDITOR
            Save();
#endif
        }

        /// <summary>
        /// Clear all cached data.
        /// </summary>
        public void Clear()
        {
            _lastSyncedAtTicks = 0;
            _minds?.Clear();

#if UNITY_EDITOR
            Save();
#endif
        }

        /// <summary>
        /// Get a human-readable string for how long ago the cache was synced.
        /// </summary>
        public string GetLastSyncedDisplay()
        {
            if (_lastSyncedAtTicks <= 0)
                return "Never";

            var elapsed = DateTime.Now - LastSyncedAt;

            if (elapsed.TotalMinutes < 1)
                return "Just now";
            if (elapsed.TotalMinutes < 60)
                return $"{(int)elapsed.TotalMinutes}m ago";
            if (elapsed.TotalHours < 24)
                return $"{(int)elapsed.TotalHours}h ago";
            if (elapsed.TotalDays < 7)
                return $"{(int)elapsed.TotalDays}d ago";

            return LastSyncedAt.ToString("MMM d");
        }

        #endregion

        #region Singleton Management

        private static EntityMindCache LoadOrCreateCache()
        {
#if UNITY_EDITOR
            const string cachePath = "Assets/LoreMind/Settings/EntityMindCache.asset";

            // Try to load existing cache
            EntityMindCache cache = AssetDatabase.LoadAssetAtPath<EntityMindCache>(cachePath);

            if (cache == null)
            {
                // Create new cache
                cache = CreateInstance<EntityMindCache>();

                // Ensure directory exists
                string directory = System.IO.Path.GetDirectoryName(cachePath);
                if (!AssetDatabase.IsValidFolder(directory))
                {
                    string parentFolder = "Assets/LoreMind";
                    if (!AssetDatabase.IsValidFolder(parentFolder))
                    {
                        AssetDatabase.CreateFolder("Assets", "LoreMind");
                    }
                    AssetDatabase.CreateFolder(parentFolder, "Settings");
                }

                // Save asset
                AssetDatabase.CreateAsset(cache, cachePath);
                AssetDatabase.SaveAssets();

                LoreMindLogger.LogDebug(LogCategory.Lore, $"Created Entity Mind cache at {cachePath}");
            }

            return cache;
#else
            // At runtime, create in-memory only (cache is editor-only for now)
            return CreateInstance<EntityMindCache>();
#endif
        }

#if UNITY_EDITOR
        /// <summary>
        /// Save cache to disk.
        /// </summary>
        public void Save()
        {
            EditorUtility.SetDirty(this);
            AssetDatabase.SaveAssets();
        }
#endif

        #endregion
    }
}
