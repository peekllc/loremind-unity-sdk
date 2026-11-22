using UnityEditor;
using UnityEngine.UIElements;
using Peek.LoreMind.Cloud.Data;

namespace Peek.LoreMind.Editor.UI
{
    /// <summary>
    /// PropertyDrawer for RuntimeContext.ContextKeyValue.
    /// Renders as a compact key-value row.
    /// </summary>
    [CustomPropertyDrawer(typeof(RuntimeContext.ContextKeyValue))]
    public class ContextKeyValueDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            return KeyValueDrawerFactory.CreateKeyValueRow(property);
        }
    }
}
