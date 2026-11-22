using System;

namespace Peek.LoreMind.Cloud.Data
{
    /// <summary>
    /// Information about an Entity Mind from the cloud.
    /// Contains the full character definition and knowledge configuration.
    /// </summary>
    [Serializable]
    public class EntityMindInfo
    {
        public string id;
        public string entityName;
        public string personality;
        public string role;
        public string speakingStyle;
        public string[] knowledgeTags;
        public string[] hints;
        public string[] restrictions;
        public string knowledgeDescription;
        public string createdAt;
        public string updatedAt;
    }

    /// <summary>
    /// Response wrapper for fetching Entity Minds list.
    /// </summary>
    [Serializable]
    public class EntityMindsResponse
    {
        public bool success;
        public EntityMindInfo[] minds;
        public string error;
        public string message;
    }
}
