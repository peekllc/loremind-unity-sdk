using UnityEngine;

namespace Peek.LoreMind.Context
{
    /// <summary>
    /// Marker component that makes a GameObject perceivable by LoreMind NPCs.
    /// Attach this to characters, objects, items, or landmarks that NPCs should be aware of.
    ///
    /// The NPC's auto-sensing will read the displayName instead of gameObject.name,
    /// allowing for rich, descriptive context like "Suspicious hooded figure" or "Glowing enchanted sword".
    /// </summary>
    [AddComponentMenu("LoreMind/Context Tag")]
    [HelpURL("https://peekgames.dev/docs/loremind-unity-sdk/context-system")]
    public class ContextTag : MonoBehaviour
    {
        [Header("Display")]
        [Tooltip("How this entity appears to NPCs. If empty, uses GameObject name.\nExamples: 'Suspicious hooded figure', 'Glowing sword', 'Ancient stone altar'")]
        [SerializeField]
        internal string _displayName = "";

        [Tooltip("Category determines how this entity is described to the NPC.")]
        [SerializeField]
        internal ContextCategory _category = ContextCategory.Object;

        [Header("Details (Optional)")]
        [Tooltip("Additional details provided when the NPC is close or paying attention.\nExample: 'Covered in dried blood' or 'Emanating a faint magical hum'")]
        [TextArea(1, 3)]
        [SerializeField]
        internal string _details = "";

        [Tooltip("Only provide details when NPC is within this distance. 0 = always provide details.")]
        [SerializeField]
        [Min(0f)]
        internal float _detailsRadius = 0f;

        /// <summary>
        /// How this entity appears to NPCs. Falls back to GameObject name if not set.
        /// </summary>
        public string DisplayName => string.IsNullOrEmpty(_displayName) ? gameObject.name : _displayName;

        /// <summary>
        /// Category of this entity (character, object, item, landmark).
        /// </summary>
        public ContextCategory Category => _category;

        /// <summary>
        /// Additional details about this entity.
        /// </summary>
        public string Details => _details;

        /// <summary>
        /// Distance within which details are provided. 0 = always.
        /// </summary>
        public float DetailsRadius => _detailsRadius;

        /// <summary>
        /// Get the display text for this entity, optionally including details based on distance.
        /// </summary>
        /// <param name="observerPosition">Position of the observing NPC</param>
        /// <returns>Display string with optional details</returns>
        public string GetDisplayText(Vector3 observerPosition)
        {
            if (string.IsNullOrEmpty(_details))
                return DisplayName;

            // Always include details if radius is 0
            if (_detailsRadius <= 0f)
                return $"{DisplayName} ({_details})";

            // Include details only if observer is close enough
            float distance = Vector3.Distance(observerPosition, transform.position);
            if (distance <= _detailsRadius)
                return $"{DisplayName} ({_details})";

            return DisplayName;
        }

        /// <summary>
        /// Check if this tag matches a specific category.
        /// </summary>
        public bool IsCategory(ContextCategory category) => _category == category;

        /// <summary>
        /// Check if this is a character (NPC, creature, etc).
        /// </summary>
        public bool IsCharacter => _category == ContextCategory.Character;

        /// <summary>
        /// Check if this is an object (furniture, decoration, etc).
        /// </summary>
        public bool IsObject => _category == ContextCategory.Object;

        /// <summary>
        /// Check if this is an item (weapon, tool, consumable, etc).
        /// </summary>
        public bool IsItem => _category == ContextCategory.Item;

        /// <summary>
        /// Check if this is a landmark (building, monument, natural feature, etc).
        /// </summary>
        public bool IsLandmark => _category == ContextCategory.Landmark;
    }

    /// <summary>
    /// Category of a perceivable entity in the game world.
    /// Determines how the entity is described to NPCs.
    /// </summary>
    public enum ContextCategory
    {
        /// <summary>Characters, NPCs, creatures, enemies</summary>
        Character,
        /// <summary>General objects like furniture, decorations, containers</summary>
        Object,
        /// <summary>Items that can be picked up: weapons, tools, consumables</summary>
        Item,
        /// <summary>Landmarks: buildings, monuments, natural features</summary>
        Landmark
    }
}
