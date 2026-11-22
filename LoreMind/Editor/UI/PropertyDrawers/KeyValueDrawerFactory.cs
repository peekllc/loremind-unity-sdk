using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace Peek.LoreMind.Editor.UI
{
    /// <summary>
    /// Shared factory for key-value pair PropertyDrawer rows.
    /// Used by ContextEntryDrawer and ContextKeyValueDrawer.
    /// </summary>
    public static class KeyValueDrawerFactory
    {
        public static VisualElement CreateKeyValueRow(SerializedProperty property)
        {
            var container = new VisualElement();
            container.AddToClassList("lm-kv-row");
            LoreMindEditorResources.ApplyCommonStyles(container);

            var keyField = new PropertyField(property.FindPropertyRelative("key"));
            keyField.AddToClassList("lm-kv-row__key");
            keyField.label = "Key";

            var valueField = new PropertyField(property.FindPropertyRelative("value"));
            valueField.AddToClassList("lm-kv-row__value");
            valueField.label = "Value";

            container.Add(keyField);
            container.Add(valueField);

            return container;
        }
    }
}
