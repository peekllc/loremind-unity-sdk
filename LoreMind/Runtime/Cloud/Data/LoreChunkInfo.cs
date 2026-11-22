using System;

namespace Peek.LoreMind.Cloud.Data
{
    /// <summary>
    /// A section of a lore document.
    /// </summary>
    [Serializable]
    public class LoreChunkInfo
    {
        public string id;
        public string content;
        public int chunkIndex;
        public string[] tags;
    }
}
