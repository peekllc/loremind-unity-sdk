using System;

namespace Peek.LoreMind.Cloud.Data
{
    /// <summary>
    /// Represents a single message in a conversation history.
    /// Used for multi-turn NPC conversations.
    /// </summary>
    [Serializable]
    public class ConversationMessage
    {
        /// <summary>
        /// Message role: "user" for player messages, "assistant" for NPC responses.
        /// </summary>
        public string role;

        /// <summary>
        /// The message content.
        /// </summary>
        public string content;

        /// <summary>
        /// Creates an empty conversation message.
        /// </summary>
        public ConversationMessage() { }

        /// <summary>
        /// Creates a conversation message with role and content.
        /// </summary>
        public ConversationMessage(string role, string content)
        {
            this.role = role;
            this.content = content;
        }

        /// <summary>
        /// Creates a user (player) message.
        /// </summary>
        public static ConversationMessage User(string content)
        {
            return new ConversationMessage("user", content);
        }

        /// <summary>
        /// Creates an assistant (NPC) message.
        /// </summary>
        public static ConversationMessage Assistant(string content)
        {
            return new ConversationMessage("assistant", content);
        }
    }
}
