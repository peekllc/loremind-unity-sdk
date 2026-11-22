using UnityEditor;
using UnityEngine.UIElements;
using Peek.LoreMind.Context;

namespace Peek.LoreMind.Editor.UI
{
    /// <summary>
    /// PropertyDrawer for LocationZone.ContextEntry.
    /// Renders as a compact key-value row.
    /// </summary>
    [CustomPropertyDrawer(typeof(ContextEntry))]
    public class ContextEntryDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            return KeyValueDrawerFactory.CreateKeyValueRow(property);
        }
    }
}
