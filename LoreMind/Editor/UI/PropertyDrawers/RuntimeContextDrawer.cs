using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;
using Peek.LoreMind.Cloud.Data;

namespace Peek.LoreMind.Editor.UI
{
    /// <summary>
    /// PropertyDrawer for RuntimeContext.
    /// Groups the 14+ fields into 7 collapsible Foldouts.
    /// Eliminates the 120-line DrawContextSection() in LoreMindNPCEditor.
    /// </summary>
    [CustomPropertyDrawer(typeof(RuntimeContext))]
    public class RuntimeContextDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var root = new VisualElement();
            LoreMindEditorResources.ApplyCommonStyles(root);

            root.Add(new HelpBox(
                "Context gives NPCs awareness of their situation. Update these at runtime to reflect the game world.",
                HelpBoxMessageType.None));

            // Location Group
            root.Add(CreateGroup("Location", property, true,
                ("location", "Location", "Where the conversation is happening (e.g., 'The Rusty Anvil Tavern')"),
                ("locationDetails", "Details", "Additional location description (e.g., 'Crowded, smoky, dim lighting')")));

            // Environment Group
            root.Add(CreateGroup("Environment", property, true,
                ("timeOfDay", "Time of Day", "e.g., 'dawn', 'midday', 'dusk', 'night'"),
                ("weather", "Weather", "e.g., 'clear', 'rainy', 'stormy', 'foggy'"),
                ("atmosphere", "Atmosphere", "e.g., 'peaceful', 'tense', 'festive', 'eerie'")));

            // Surroundings Group
            root.Add(CreateGroup("Surroundings", property, false,
                ("nearbyCharacters", "Nearby Characters", "Other characters the NPC can see"),
                ("nearbyObjects", "Nearby Objects", "Notable objects in the scene")));

            // Situation Group
            root.Add(CreateGroup("Situation", property, false,
                ("situation", "Current Situation", "e.g., 'in_combat', 'shopping', 'exploring'"),
                ("recentEvents", "Recent Events", "Events the NPC would know about, newest first")));

            // NPC State Group
            root.Add(CreateGroup("NPC State", property, true,
                ("npcMood", "Mood", "NPC's current mood (e.g., 'cheerful', 'suspicious', 'nervous')"),
                ("npcActivity", "Activity", "What the NPC is doing (e.g., 'smithing', 'patrolling', 'tending bar')")));

            // Player Observation Group
            root.Add(CreateGroup("Player Observation", property, false,
                ("playerAppearance", "Appearance", "What the NPC observes (e.g., 'battle-worn', 'well-equipped')"),
                ("playerReputation", "Reputation", "Player's reputation (e.g., 'trusted ally', 'stranger', 'enemy')"),
                ("playerVisibleItems", "Visible Items", "Notable items the player is carrying")));

            // Custom Group
            root.Add(CreateGroup("Custom", property, false,
                ("custom", "Custom Context", "Any additional game-specific context (max 500 chars)")));

            // Custom entries list (uses the ContextKeyValueDrawer automatically)
            var customEntriesProp = property.FindPropertyRelative("_customEntries");
            if (customEntriesProp != null)
            {
                var listField = new PropertyField(customEntriesProp, "Custom Entries");
                root.Add(listField);
            }

            return root;
        }

        private Foldout CreateGroup(string title, SerializedProperty parent, bool defaultOpen,
            params (string propName, string label, string tooltip)[] fields)
        {
            var foldout = new Foldout { text = title, value = defaultOpen };
            foldout.AddToClassList("lm-context-group");

            foreach (var (propName, label, tooltip) in fields)
            {
                var prop = parent.FindPropertyRelative(propName);
                if (prop != null)
                {
                    var field = new PropertyField(prop, label);
                    field.tooltip = tooltip;
                    foldout.Add(field);
                }
            }

            return foldout;
        }
    }
}
