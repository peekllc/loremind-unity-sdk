using UnityEngine;
using Peek.LoreMind.Context;

namespace Peek.LoreMind.Examples
{
    /// <summary>
    /// Demo implementation of INpcContextProvider.
    /// Attach this to the same GameObject as LoreMindNPC.
    ///
    /// In a real game, this would read from your actual game systems:
    /// - Quest/story manager for situation
    /// - AI system for NPC mood/activity
    /// - Player state for appearance/reputation
    /// - Inventory system for visible items
    /// - Event system for recent events
    ///
    /// This demo uses Inspector fields to simulate those systems.
    /// The context is gathered ON-DEMAND when the NPC needs it.
    /// </summary>
    [AddComponentMenu("LoreMind/Examples/Demo Context Provider")]
    public class DemoContextProvider : MonoBehaviour, INpcContextProvider
    {
        [Header("Situation (from Quest/Story System)")]
        [Tooltip("What's currently happening - your quest manager would provide this")]
        [TextArea(2, 4)]
        [SerializeField] private string _situation = "Processing a newcomer who arrived unannounced during heightened security protocols";

        [Header("NPC State (from AI/Behavior System)")]
        [Tooltip("NPC's current emotional state - your AI system would provide this")]
        [SerializeField] private string _npcMood = "suspicious but professional";
        [Tooltip("What NPC is doing - your AI system would provide this")]
        [SerializeField] private string _npcActivity = "conducting security screening";

        [Header("Player Observation (from Player/Inventory System)")]
        [Tooltip("What NPC sees when looking at player - your character system would provide this")]
        [SerializeField] private string _playerAppearance = "Disheveled traveler in worn clothes, no visible weapons";
        [Tooltip("NPC's knowledge of player - your reputation system would provide this")]
        [SerializeField] private string _playerReputation = "Unknown, but carrying a valid ID with authorization for passage";
        [Tooltip("Items NPC can see on player - your inventory system would provide this")]
        [SerializeField] private string[] _playerVisibleItems = new string[]
        {
            "Worn leather satchel",
            "Faded ID card, but when scanned registers as valid and authorized for access",
            "Strange metallic device, perhaps a smartphone"
        };

        [Header("Recent Events (from Event System)")]
        [Tooltip("What this NPC has witnessed - your event system would provide this")]
        [SerializeField] private string[] _recentEvents = new string[]
        {
            "Newcomer approached the checkpoint requesting entry"
        };

        /// <summary>
        /// Called by LoreMindNPC on-demand, just before making an API request.
        /// This is where you'd read current state from your actual game systems.
        /// </summary>
        public NpcContextData GetCurrentContext()
        {
            // In a real game, you'd read from your systems here:
            // _situation = QuestManager.Instance.GetCurrentSituation(this);
            // _npcMood = AISystem.GetMood(this);
            // _playerVisibleItems = InventorySystem.GetVisibleItems(player);
            // etc.

            return new NpcContextData
            {
                situation = _situation,
                npcMood = _npcMood,
                npcActivity = _npcActivity,
                playerAppearance = _playerAppearance,
                playerReputation = _playerReputation,
                playerVisibleItems = _playerVisibleItems,
                recentEvents = _recentEvents
            };
        }

        // === Example methods your game systems would call ===

        /// <summary>
        /// Call when the situation changes (quest progresses, story beat, etc.)
        /// </summary>
        public void SetSituation(string situation) => _situation = situation;

        /// <summary>
        /// Call when NPC's mood changes (player action, event, etc.)
        /// </summary>
        public void SetMood(string mood) => _npcMood = mood;

        /// <summary>
        /// Call when something happens the NPC should know about
        /// </summary>
        public void AddRecentEvent(string eventDesc)
        {
            var list = new System.Collections.Generic.List<string>(_recentEvents);
            list.Insert(0, eventDesc);
            _recentEvents = list.ToArray();
        }
    }
}
