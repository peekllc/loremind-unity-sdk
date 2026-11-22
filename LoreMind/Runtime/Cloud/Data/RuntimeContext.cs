using System;
using System.Collections.Generic;
using UnityEngine;

namespace Peek.LoreMind.Cloud.Data
{
    /// <summary>
    /// Runtime situational context from the game world.
    /// Gives NPCs awareness of their current situation, environment, and surroundings.
    /// All fields are optional - pass what's relevant for your game.
    /// </summary>
    [Serializable]
    public class RuntimeContext
    {
        #region Location

        /// <summary>
        /// Where the conversation is happening (e.g., "The Rusty Anvil Tavern")
        /// </summary>
        public string location;

        /// <summary>
        /// Additional location description (e.g., "Crowded, smoky, dim lighting")
        /// </summary>
        public string locationDetails;

        #endregion

        #region Environment

        /// <summary>
        /// Time of day (e.g., "dawn", "midday", "dusk", "night", "midnight")
        /// </summary>
        public string timeOfDay;

        /// <summary>
        /// Current weather (e.g., "clear", "rainy", "stormy", "foggy")
        /// </summary>
        public string weather;

        /// <summary>
        /// Scene atmosphere (e.g., "peaceful", "tense", "festive", "eerie")
        /// </summary>
        public string atmosphere;

        #endregion

        #region Surroundings

        /// <summary>
        /// Other characters the NPC can see (e.g., ["Guards", "Elara the Bard"])
        /// </summary>
        public string[] nearbyCharacters;

        /// <summary>
        /// Notable objects in the scene (e.g., ["Candles", "Weapons rack"])
        /// </summary>
        public string[] nearbyObjects;

        #endregion

        #region Situation

        /// <summary>
        /// Current situation or interaction type (e.g., "in_combat", "shopping", "exploring")
        /// </summary>
        public string situation;

        /// <summary>
        /// Recent game events the NPC would know about, newest first
        /// (e.g., ["City guards came asking about missing nobles", "A bar fight broke out"])
        /// </summary>
        public string[] recentEvents;

        #endregion

        #region NPC State

        /// <summary>
        /// NPC's current mood (e.g., "cheerful", "suspicious", "nervous", "tired")
        /// </summary>
        public string npcMood;

        /// <summary>
        /// What the NPC is currently doing (e.g., "smithing", "patrolling", "tending bar")
        /// </summary>
        public string npcActivity;

        #endregion

        #region Player Observation

        /// <summary>
        /// What the NPC observes about the player's appearance
        /// (e.g., "battle-worn", "well-equipped", "wounded")
        /// </summary>
        public string playerAppearance;

        /// <summary>
        /// Player's reputation with this NPC or faction
        /// (e.g., "trusted ally", "stranger", "enemy", "local hero")
        /// </summary>
        public string playerReputation;

        /// <summary>
        /// Notable items the player is visibly carrying
        /// (e.g., ["Enchanted sword", "Royal insignia"])
        /// </summary>
        public string[] playerVisibleItems;

        #endregion

        #region Custom

        /// <summary>
        /// Any additional game-specific context (max 500 characters)
        /// </summary>
        public string custom;

        /// <summary>
        /// Flexible custom context as key-value pairs.
        /// Use this for game-specific context that doesn't fit the predefined fields.
        /// </summary>
        [SerializeField]
        private List<ContextKeyValue> _customEntries = new List<ContextKeyValue>();

        /// <summary>
        /// Key-value pair for custom context.
        /// </summary>
        [Serializable]
        public class ContextKeyValue
        {
            public string key;
            public string value;
        }

        /// <summary>
        /// Read-only access to custom context entries.
        /// </summary>
        public IReadOnlyList<ContextKeyValue> CustomEntries => _customEntries;

        /// <summary>
        /// Set a custom context key-value pair.
        /// </summary>
        public void SetCustom(string key, string value)
        {
            if (string.IsNullOrEmpty(key)) return;

            var existing = _customEntries.Find(e => e.key == key);
            if (existing != null)
            {
                existing.value = value;
            }
            else
            {
                _customEntries.Add(new ContextKeyValue { key = key, value = value });
            }
        }

        /// <summary>
        /// Get a custom context value by key.
        /// </summary>
        public string GetCustom(string key)
        {
            return _customEntries.Find(e => e.key == key)?.value;
        }

        /// <summary>
        /// Remove a custom context entry.
        /// </summary>
        public void RemoveCustom(string key)
        {
            _customEntries.RemoveAll(e => e.key == key);
        }

        /// <summary>
        /// Clear all custom context entries.
        /// </summary>
        public void ClearCustomEntries()
        {
            _customEntries.Clear();
        }

        #endregion

        #region Utility Methods

        /// <summary>
        /// Returns true if any context field has a value.
        /// </summary>
        public bool HasAnyContext()
        {
            return !string.IsNullOrEmpty(location) ||
                   !string.IsNullOrEmpty(locationDetails) ||
                   !string.IsNullOrEmpty(timeOfDay) ||
                   !string.IsNullOrEmpty(weather) ||
                   !string.IsNullOrEmpty(atmosphere) ||
                   (nearbyCharacters != null && nearbyCharacters.Length > 0) ||
                   (nearbyObjects != null && nearbyObjects.Length > 0) ||
                   !string.IsNullOrEmpty(situation) ||
                   (recentEvents != null && recentEvents.Length > 0) ||
                   !string.IsNullOrEmpty(npcMood) ||
                   !string.IsNullOrEmpty(npcActivity) ||
                   !string.IsNullOrEmpty(playerAppearance) ||
                   !string.IsNullOrEmpty(playerReputation) ||
                   (playerVisibleItems != null && playerVisibleItems.Length > 0) ||
                   !string.IsNullOrEmpty(custom) ||
                   (_customEntries != null && _customEntries.Count > 0);
        }

        /// <summary>
        /// Creates a copy of this context.
        /// </summary>
        public RuntimeContext Clone()
        {
            var clone = new RuntimeContext
            {
                location = location,
                locationDetails = locationDetails,
                timeOfDay = timeOfDay,
                weather = weather,
                atmosphere = atmosphere,
                nearbyCharacters = nearbyCharacters != null ? (string[])nearbyCharacters.Clone() : null,
                nearbyObjects = nearbyObjects != null ? (string[])nearbyObjects.Clone() : null,
                situation = situation,
                recentEvents = recentEvents != null ? (string[])recentEvents.Clone() : null,
                npcMood = npcMood,
                npcActivity = npcActivity,
                playerAppearance = playerAppearance,
                playerReputation = playerReputation,
                playerVisibleItems = playerVisibleItems != null ? (string[])playerVisibleItems.Clone() : null,
                custom = custom
            };

            // Deep copy custom entries
            if (_customEntries != null && _customEntries.Count > 0)
            {
                foreach (var entry in _customEntries)
                {
                    clone.SetCustom(entry.key, entry.value);
                }
            }

            return clone;
        }

        #endregion
    }
}
