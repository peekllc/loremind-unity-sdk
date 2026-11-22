using System;

namespace Peek.LoreMind.Cloud.Data
{
    /// <summary>
    /// Response from the NPC respond endpoint.
    /// </summary>
    [Serializable]
    public class NPCResponse
    {
        /// <summary>
        /// Whether the request was successful
        /// </summary>
        public bool success;

        /// <summary>
        /// Generated response text from the NPC
        /// </summary>
        public string response;

        /// <summary>
        /// Character name that generated the response
        /// </summary>
        public string character;

        /// <summary>
        /// Response metadata (memory checkpoint status)
        /// </summary>
        public ResponseMetadata metadata;

        /// <summary>
        /// Error code if request failed (e.g., "INSUFFICIENT_CREDITS")
        /// </summary>
        public string error;

        /// <summary>
        /// Human-readable error message if request failed
        /// </summary>
        public string message;

        /// <summary>
        /// Retry-after seconds (for rate limiting)
        /// </summary>
        public int retryAfter;
    }
}
