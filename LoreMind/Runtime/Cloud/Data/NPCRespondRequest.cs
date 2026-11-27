using System;

namespace Peek.LoreMind.Cloud.Data
{
    /// <summary>
    /// Request payload for NPC response generation via /npc/interact endpoint.
    /// </summary>
    [Serializable]
    public class NPCRespondRequest
    {
        /// <summary>
        /// Player's input text (transcribed speech or typed).
        /// Required. Max 2000 characters (the server rejects longer text with VALIDATION_ERROR).
        /// </summary>
        public string text;

        /// <summary>
        /// Entity Mind ID from the LoreMind dashboard.
        /// REQUIRED. The server uses this to load the NPC's personality, backstory,
        /// relationships, knowledge filters, and response configuration.
        /// </summary>
        public string entityMindId;

        /// <summary>
        /// Player ID for Server Mediated mode.
        /// Required for per-player rate limiting and long-term memory.
        /// Your game server provides this - LoreMind doesn't manage player accounts.
        /// Examples: "steam_76561198012345678", "usr_abc123", "player_42"
        /// </summary>
        public string playerId;

        /// <summary>
        /// Long-term memory options for this interaction.
        /// Requires Server Mediated mode with playerId set.
        /// </summary>
        public MemoryOptions memory;

        /// <summary>
        /// Runtime situational context from the game world.
        /// Gives the NPC awareness of location, weather, nearby characters, etc.
        /// </summary>
        public RuntimeContext context;

        /// <summary>
        /// Conversation history for multi-turn conversations.
        /// Include previous user/assistant messages for context.
        /// </summary>
        public ConversationMessage[] conversationHistory;

        /// <summary>
        /// Optional subset of the Entity Mind's knowledge tags to use for this request.
        /// Narrows which lore the NPC uses; it can only restrict, never expand access.
        /// Sent by every built-in transport. At most 50 tags of at most 100 characters
        /// each; a null, empty or whitespace tag, or more than that, is a VALIDATION_ERROR
        /// and nothing is sent (tags are never silently dropped). Tags the Entity Mind
        /// does not have are ignored and reported in metadata.warnings; if none of them
        /// exist on the Entity Mind, the request fails with UNKNOWN_KNOWLEDGE_TAGS and no
        /// reply. Null or empty uses all of the mind's tags.
        /// </summary>
        public string[] activeKnowledgeTags;

        /// <summary>
        /// Optional token that proves which player this request is for, signed by your
        /// game's backend for <see cref="playerId"/>. Sent as <c>playerAssertion</c> only
        /// when set. At most 4,096 characters; a longer one is a VALIDATION_ERROR and
        /// nothing is sent.
        ///
        /// When your project requires signed players, every long-term memory request
        /// (<see cref="MemoryOptions.retrieve"/> true) needs a valid token, or it fails with
        /// <see cref="LoreMindErrorCodes.PlayerAssertionRequired"/> or
        /// <see cref="LoreMindErrorCodes.PlayerAssertionInvalid"/>. When it is not
        /// required, the token is ignored.
        ///
        /// Your server signs the token (an HS256 JWT whose <c>sub</c> is the playerId,
        /// valid for at most 1 hour) with your project's player signing secret. Keep the
        /// signing secret on your server: never put it in a game build. A token expires,
        /// so get a new one from your backend for each request. See
        /// https://loremind.peekgames.dev/docs/api/signed-players
        /// <code>
        /// // On a dedicated server, for the player this request is for
        /// request.playerId = session.PlayerId;
        /// request.playerAssertion = await myBackend.SignLoreMindPlayerAsync(session.PlayerId);
        /// </code>
        /// </summary>
        public string playerAssertion;
    }

    /// <summary>
    /// Long-term memory options for NPC interactions.
    /// Allows NPCs to remember past interactions with specific players.
    /// Requires Server Mediated mode with playerId set.
    /// LoreMind stores new memories only when long-term memory is turned on for the
    /// project (set by LoreMind support, with the memory agreement on record; not
    /// available for projects marked Players under 18).
    /// </summary>
    [Serializable]
    public class MemoryOptions
    {
        /// <summary>
        /// If true, retrieve past memories about this player before responding.
        /// The NPC will have access to facts from previous conversations.
        /// </summary>
        public bool retrieve;
    }
}
