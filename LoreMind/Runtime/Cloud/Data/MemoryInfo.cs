using System;

namespace Peek.LoreMind.Cloud.Data
{
    /// <summary>
    /// Information about a stored memory for a player-NPC pair.
    /// </summary>
    [Serializable]
    public class MemoryInfo
    {
        /// <summary>Database ID of the memory.</summary>
        public string id;

        /// <summary>The memory content/text.</summary>
        public string content;

        /// <summary>Entity Mind ID this memory is associated with.</summary>
        public string mindId;

        /// <summary>Importance score (0-1).</summary>
        public float importance;

        /// <summary>ISO timestamp when the memory was created.</summary>
        public string createdAt;
    }

    /// <summary>
    /// Response wrapper for fetching memories list.
    /// </summary>
    [Serializable]
    public class MemoriesResponse
    {
        public bool success;
        public MemoryInfo[] memories;
        public int totalCount;
        public string error;
        public string message;
    }

    /// <summary>
    /// Response for memory deletion operations.
    /// </summary>
    [Serializable]
    public class ClearMemoriesResponse
    {
        public bool success;
        public int deletedCount;
        public string error;
        public string message;
    }
}
