using System;

namespace Peek.LoreMind.Cloud.Data
{
    /// <summary>
    /// Information about a relationship between two Entity Minds.
    /// </summary>
    [Serializable]
    public class RelationshipInfo
    {
        public string id;
        public string type;
        public string customTypeId;
        public RelationshipCustomTypeRef customType;
        public string description;
        public RelationshipEntityRef fromEntity;
        public RelationshipEntityRef toEntity;
        public string createdAt;
        public string updatedAt;
    }

    /// <summary>
    /// Simplified entity reference on a relationship.
    /// </summary>
    [Serializable]
    public class RelationshipEntityRef
    {
        public string id;
        public string entityName;
    }

    /// <summary>
    /// Simplified custom type reference on a relationship.
    /// </summary>
    [Serializable]
    public class RelationshipCustomTypeRef
    {
        public string id;
        public string name;
        public string color;
    }

    /// <summary>
    /// Response wrapper for fetching relationships list.
    /// </summary>
    [Serializable]
    public class RelationshipsResponse
    {
        public bool success;
        public RelationshipInfo[] relationships;
        public int totalCount;
        public string error;
        public string message;
    }
}
