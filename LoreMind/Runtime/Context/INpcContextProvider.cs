namespace Peek.LoreMind.Context
{
    /// <summary>
    /// Interface for components that provide dynamic context to an NPC.
    /// Implement this on your game-specific context provider and attach it
    /// to or near the NPC. LoreMindNPC will call this on-demand before API requests.
    ///
    /// This allows your game systems (quest, AI, inventory, etc.) to provide
    /// context lazily - only when the NPC actually needs it for a conversation.
    /// </summary>
    public interface INpcContextProvider
    {
        /// <summary>
        /// Called by LoreMindNPC just before making an API request.
        /// Return the current game state relevant to this NPC.
        /// </summary>
        NpcContextData GetCurrentContext();
    }

    /// <summary>
    /// Data structure for context provided by game systems.
    /// Only populate fields that are relevant - null/empty fields are ignored.
    /// </summary>
    public class NpcContextData
    {
        // From quest/story system
        public string situation;

        // From AI/behavior system
        public string npcMood;
        public string npcActivity;

        // From player observation
        public string playerAppearance;
        public string playerReputation;
        public string[] playerVisibleItems;

        // From event system
        public string[] recentEvents;
    }
}
