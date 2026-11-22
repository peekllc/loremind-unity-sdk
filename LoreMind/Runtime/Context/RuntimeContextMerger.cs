using System.Collections.Generic;
using Peek.LoreMind.Cloud.Data;

namespace Peek.LoreMind.Context
{
    /// <summary>
    /// Builds the context sent with one NPC request from every source: the NPC's own
    /// <see cref="RuntimeContext"/>, the <see cref="GlobalContextManager"/>, the entities
    /// it currently senses, and an <see cref="INpcContextProvider"/>.
    ///
    /// The NPC's own context is never modified: each request gets a fresh copy, so
    /// global values stay current, entities that walked away are no longer reported,
    /// and events do not pile up from one request to the next.
    /// </summary>
    internal static class RuntimeContextMerger
    {
        /// <summary>
        /// Returns the merged context for one request.
        /// </summary>
        /// <param name="local">The NPC's own context (not modified)</param>
        /// <param name="global">Global context to overlay, or null when not synced</param>
        /// <param name="sensedCharacters">Characters sensed right now, closest first; null when sensing is off</param>
        /// <param name="sensedObjects">Objects sensed right now, closest first; null when sensing is off</param>
        /// <param name="provided">Context from an INpcContextProvider, or null</param>
        /// <param name="maxRecentEvents">Most recent events to send</param>
        /// <param name="maxNearbyEntities">Most nearby characters (and objects) to send</param>
        public static RuntimeContext Merge(
            RuntimeContext local,
            GlobalContextManager global,
            IReadOnlyList<string> sensedCharacters,
            IReadOnlyList<string> sensedObjects,
            NpcContextData provided,
            int maxRecentEvents,
            int maxNearbyEntities)
        {
            var context = local != null ? local.Clone() : new RuntimeContext();

            // Global state: time of day is global (the sun is the same everywhere).
            // Weather and atmosphere are local (LocationZone or the NPC's own context).
            if (global != null)
            {
                if (!string.IsNullOrEmpty(global.TimeOfDay))
                    context.timeOfDay = global.TimeOfDay;

                // Global custom values apply unless the NPC sets the same key itself
                foreach (var entry in global.CustomContext)
                {
                    if (entry == null || string.IsNullOrEmpty(entry.key)) continue;
                    if (string.IsNullOrEmpty(context.GetCustom(entry.key)))
                        context.SetCustom(entry.key, entry.value);
                }
            }

            // Sensing is authoritative for what is nearby right now. Entries set by
            // hand on the NPC's own context are kept after the sensed ones.
            if (sensedCharacters != null)
                context.nearbyCharacters = Combine(maxNearbyEntities, sensedCharacters, local?.nearbyCharacters);
            if (sensedObjects != null)
                context.nearbyObjects = Combine(maxNearbyEntities, sensedObjects, local?.nearbyObjects);

            // Game systems (quest, AI, inventory) override the NPC's own values when they say something
            if (provided != null)
            {
                if (!string.IsNullOrEmpty(provided.situation))
                    context.situation = provided.situation;
                if (!string.IsNullOrEmpty(provided.npcMood))
                    context.npcMood = provided.npcMood;
                if (!string.IsNullOrEmpty(provided.npcActivity))
                    context.npcActivity = provided.npcActivity;
                if (!string.IsNullOrEmpty(provided.playerAppearance))
                    context.playerAppearance = provided.playerAppearance;
                if (!string.IsNullOrEmpty(provided.playerReputation))
                    context.playerReputation = provided.playerReputation;
                if (provided.playerVisibleItems != null && provided.playerVisibleItems.Length > 0)
                    context.playerVisibleItems = (string[])provided.playerVisibleItems.Clone();
            }

            // Recent events, each source newest first: the provider's (gathered just now),
            // then the NPC's own, then global world events. Duplicates are dropped and
            // only the first maxRecentEvents are kept.
            context.recentEvents = Combine(maxRecentEvents,
                provided?.recentEvents,
                local?.recentEvents,
                global?.RecentWorldEvents);

            return context;
        }

        private static string[] Combine(int max, params IReadOnlyList<string>[] sources)
        {
            var seen = new HashSet<string>();
            var result = new List<string>();

            foreach (var source in sources)
            {
                if (source == null) continue;
                foreach (var item in source)
                {
                    if (result.Count >= max)
                        break;
                    if (string.IsNullOrEmpty(item) || !seen.Add(item))
                        continue;
                    result.Add(item);
                }
            }

            return result.Count > 0 ? result.ToArray() : null;
        }
    }
}
