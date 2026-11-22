using System;

namespace Peek.LoreMind.Cloud.Data
{
    /// <summary>
    /// Information about a custom relationship type.
    /// </summary>
    [Serializable]
    public class CustomRelationshipTypeInfo
    {
        public string id;
        public string name;
        public string description;
        public string color;
        public bool isSymmetric;
        public string inverseTypeId;
        public string[] conflictsWithBuiltIn;
        public string[] conflictsWithCustom;
        public int usageCount;
        public string createdAt;
        public string updatedAt;
    }

    /// <summary>
    /// Response wrapper for fetching custom relationship types list.
    /// </summary>
    [Serializable]
    public class CustomRelationshipTypesResponse
    {
        public bool success;
        public CustomRelationshipTypeInfo[] customTypes;
        public string error;
        public string message;
    }
}
