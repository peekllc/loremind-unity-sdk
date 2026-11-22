using System;

namespace Peek.LoreMind.Cloud.Data
{
    /// <summary>
    /// Metadata included with each NPC response.
    /// </summary>
    [Serializable]
    public class ResponseMetadata
    {
        /// <summary>
        /// True when earlier turns were moved to long-term memory; the SDK then trims
        /// its conversation history.
        /// </summary>
        public bool memoryCheckpoint;

        /// <summary>
        /// Server notes about this request, for example activeKnowledgeTags that the
        /// Entity Mind does not have (they are ignored and the NPC answers from the known
        /// ones; when none of the requested tags exist, the request fails with
        /// UNKNOWN_KNOWLEDGE_TAGS instead). Null or empty when there is nothing to report.
        /// The built-in transports log each one as a Console warning in the Editor and
        /// Development Builds, whatever the Log Level; they are not meant for players.
        /// </summary>
        public string[] warnings;
    }
}
