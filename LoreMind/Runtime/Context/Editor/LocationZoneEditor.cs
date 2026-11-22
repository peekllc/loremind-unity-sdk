#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace Peek.LoreMind.Context.Editor
{
    /// <summary>
    /// Custom editor for LocationZone with enhanced scene visualization.
    /// </summary>
    [CustomEditor(typeof(LocationZone))]
    public class LocationZoneEditor : UnityEditor.Editor
    {
        private LocationZone _zone;

        private void OnEnable()
        {
            _zone = (LocationZone)target;
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            // Header
            EditorGUILayout.LabelField("Location Zone", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "NPCs entering this zone will have their location context updated automatically.",
                MessageType.None);

            EditorGUILayout.Space(5);

            // Location fields
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_locationName"),
                new GUIContent("Location Name", "Name shown to NPCs (e.g., 'The Rusty Tavern')"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_locationDetails"),
                new GUIContent("Details", "Additional details (e.g., 'Crowded and smoky')"));

            EditorGUILayout.Space(5);

            // Environment (weather + atmosphere are LOCAL to zones)
            EditorGUILayout.LabelField("Environment", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_weather"),
                new GUIContent("Weather", "Weather in this zone (e.g., 'clear', 'rainy', 'foggy')"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_atmosphere"),
                new GUIContent("Atmosphere", "Mood in this zone (e.g., 'tense', 'festive', 'eerie')"));

            EditorGUILayout.Space(5);

            // Custom context
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_customContext"),
                new GUIContent("Custom Context", "Additional context key-value pairs"));

            EditorGUILayout.Space(5);

            // Behavior
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_clearOnExit"),
                new GUIContent("Clear On Exit", "Clear location when NPC exits (otherwise location persists)"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_priority"),
                new GUIContent("Priority", "Higher priority zones override lower ones when overlapping"));

            // Collider check
            var collider = _zone.GetComponent<Collider>();
            if (collider == null)
            {
                EditorGUILayout.Space(5);
                EditorGUILayout.HelpBox("Add a Collider component to define the zone area.", MessageType.Warning);

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Add Box Collider"))
                {
                    Undo.AddComponent<BoxCollider>(_zone.gameObject).isTrigger = true;
                }
                if (GUILayout.Button("Add Sphere Collider"))
                {
                    Undo.AddComponent<SphereCollider>(_zone.gameObject).isTrigger = true;
                }
                EditorGUILayout.EndHorizontal();
            }
            else if (!collider.isTrigger)
            {
                EditorGUILayout.Space(5);
                EditorGUILayout.HelpBox("Collider should be set as Trigger.", MessageType.Warning);
                if (GUILayout.Button("Set as Trigger"))
                {
                    Undo.RecordObject(collider, "Set Trigger");
                    collider.isTrigger = true;
                }
            }

            serializedObject.ApplyModifiedProperties();
        }

        private void OnSceneGUI()
        {
            if (_zone == null) return;

            // Draw label in scene
            string label = string.IsNullOrEmpty(_zone.LocationName) ? "(unnamed zone)" : _zone.LocationName;

            Handles.color = new Color(0.2f, 0.6f, 1f, 1f);
            Handles.Label(_zone.transform.position + Vector3.up * 2f, label, EditorStyles.whiteBoldLabel);
        }
    }
}
#endif
