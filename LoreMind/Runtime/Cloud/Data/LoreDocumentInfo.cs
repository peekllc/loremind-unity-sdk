using System;

namespace Peek.LoreMind.Cloud.Data
{
    /// <summary>
    /// Information about a lore document from the cloud.
    /// Contains document metadata, tags, and optionally full content and chunks.
    /// </summary>
    [Serializable]
    public class LoreDocumentInfo
    {
        public string id;
        public string name;
        public string content;
        public string folder;
        public string status;
        public int chunkCount;
        public string createdAt;
        public string updatedAt;
        public string processedAt;
        public LoreDocumentTagInfo[] tags;
        public LoreChunkInfo[] chunks;
        public LoreDocumentLocationRef location;
    }

    /// <summary>
    /// Tag reference on a document (simplified tag info).
    /// </summary>
    [Serializable]
    public class LoreDocumentTagInfo
    {
        public string id;
        public string name;
        public string category;
        public string color;
        public bool isDefault;
    }

    /// <summary>
    /// Location reference on a document (simplified).
    /// </summary>
    [Serializable]
    public class LoreDocumentLocationRef
    {
        public string id;
        public string name;
    }

    /// <summary>
    /// Response wrapper for fetching document list.
    /// </summary>
    [Serializable]
    public class LoreDocumentsResponse
    {
        public bool success;
        public LoreDocumentInfo[] documents;
        public LoreDocumentsPagination pagination;
        public string error;
        public string message;
    }

    /// <summary>
    /// Pagination info for document list responses.
    /// </summary>
    [Serializable]
    public class LoreDocumentsPagination
    {
        public int total;
        public int limit;
        public int offset;
        public bool hasMore;
    }

    /// <summary>
    /// Response wrapper for fetching a single document.
    /// </summary>
    [Serializable]
    public class LoreDocumentResponse
    {
        public bool success;
        public LoreDocumentInfo document;
        public string error;
        public string message;
    }
}
