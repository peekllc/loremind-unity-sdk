using System;

namespace Peek.LoreMind.Cloud.Data
{
    /// <summary>
    /// Information about a location from the cloud.
    /// </summary>
    [Serializable]
    public class LoreLocationInfo
    {
        public string id;
        public string name;
        public string description;
        public string documentId;
        public LocationDocumentRef document;
        public int entityMindCount;
        public string createdAt;
        public string updatedAt;
    }

    /// <summary>
    /// Simplified document reference on a location.
    /// </summary>
    [Serializable]
    public class LocationDocumentRef
    {
        public string id;
        public string name;
    }

    /// <summary>
    /// Response wrapper for fetching locations list.
    /// </summary>
    [Serializable]
    public class LocationsResponse
    {
        public bool success;
        public LoreLocationInfo[] locations;
        public int totalCount;
        public string error;
        public string message;
    }
}
