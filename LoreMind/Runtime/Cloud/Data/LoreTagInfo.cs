using System;

namespace Peek.LoreMind.Cloud.Data
{
    /// <summary>
    /// Information about a lore tag from the cloud.
    /// </summary>
    [Serializable]
    public class LoreTagInfo
    {
        public string id;
        public string name;
        public string category; // LOCATION, CHARACTER, ITEM, TOPIC, SPOILER_LEVEL, CUSTOM
        public string color;
        public int documentCount;
    }

    /// <summary>
    /// Response wrapper for fetching Tags list.
    /// </summary>
    [Serializable]
    public class LoreTagsResponse
    {
        public bool success;
        public LoreTagInfo[] tags;
        public string error;
        public string message;
    }
}
