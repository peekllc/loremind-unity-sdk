#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace Peek.LoreMind.Context.Editor
{
    /// <summary>
    /// Custom editor for ContextTag with preview and scene visualization.
    /// </summary>
    [CustomEditor(typeof(ContextTag))]
    public class ContextTagEditor : UnityEditor.Editor
    {
        private ContextTag _tag;
        private GUIStyle _sectionBoxStyle;
        private GUIStyle _previewStyle;

        private void OnEnable()
        {
            _tag = (ContextTag)target;
        }

        private void InitializeStyles()
        {
            if (_sectionBoxStyle == null)
            {
                _sectionBoxStyle = new GUIStyle(EditorStyles.helpBox)
                {
                    padding = new RectOffset(12, 12, 8, 8),
                    margin = new RectOffset(0, 0, 4, 8)
                };
            }

            if (_previewStyle == null)
            {
                _previewStyle = new GUIStyle(EditorStyles.wordWrappedLabel)
                {
                    fontStyle = FontStyle.Italic
                };
            }
        }

        public override void OnInspectorGUI()
        {
            InitializeStyles();
            serializedObject.Update();

            // Display
            EditorGUILayout.LabelField("Display", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(_sectionBoxStyle);

            EditorGUILayout.PropertyField(serializedObject.FindProperty("_displayName"),
                new GUIContent("Display Name", "How NPCs perceive this (e.g., 'Suspicious hooded figure')"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_category"),
                new GUIContent("Category", "Type of entity: Character, Object, Item, or Landmark"));

            EditorGUILayout.EndVertical();

            // Details
            EditorGUILayout.LabelField("Details (Optional)", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(_sectionBoxStyle);

            EditorGUILayout.PropertyField(serializedObject.FindProperty("_details"),
                new GUIContent("Details", "Additional context when NPC is close (e.g., 'Covered in dried blood')"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_detailsRadius"),
                new GUIContent("Details Radius", "Distance within which details are shared. 0 = always visible."));

            EditorGUILayout.EndVertical();

            // Preview — shows exactly what the NPC will perceive
            EditorGUILayout.LabelField("NPC Perception", EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(_sectionBoxStyle);

            string displayText = _tag.GetDisplayText(_tag.transform.position);
            EditorGUILayout.LabelField(displayText, _previewStyle);

            EditorGUILayout.EndVertical();

            // Collider check
            var collider = _tag.GetComponent<Collider>();
            if (collider == null)
            {
                EditorGUILayout.HelpBox(
                    "Add a Collider for NPC proximity detection.",
                    MessageType.Warning);

                if (GUILayout.Button("Add Box Collider"))
                {
                    Undo.AddComponent<BoxCollider>(_tag.gameObject);
                }
            }

            serializedObject.ApplyModifiedProperties();
        }

        private void OnSceneGUI()
        {
            if (_tag == null) return;

            // Draw details radius if set
            if (_tag.DetailsRadius > 0)
            {
                Handles.color = new Color(0.2f, 0.8f, 0.3f, 0.2f);
                Handles.DrawSolidDisc(_tag.transform.position, Vector3.up, _tag.DetailsRadius);

                Handles.color = new Color(0.2f, 0.8f, 0.3f, 0.8f);
                Handles.DrawWireDisc(_tag.transform.position, Vector3.up, _tag.DetailsRadius);
            }

            // Draw label
            Handles.color = GetCategoryColor(_tag.Category);
            Handles.Label(_tag.transform.position + Vector3.up * 1.5f, _tag.DisplayName);
        }

        private Color GetCategoryColor(ContextCategory category)
        {
            switch (category)
            {
                case ContextCategory.Character: return new Color(0.2f, 0.6f, 1f);
                case ContextCategory.Object: return new Color(0.6f, 0.6f, 0.6f);
                case ContextCategory.Item: return new Color(1f, 0.8f, 0.2f);
                case ContextCategory.Landmark: return new Color(0.4f, 0.8f, 0.4f);
                default: return Color.white;
            }
        }
    }
}
#endif
