using System;
using System.Collections.Generic;
using UnityEngine;
using Peek.LoreMind.Core;

namespace Peek.LoreMind.Context
{
    /// <summary>
    /// Trigger-based zone that updates NPC location context when they enter.
    /// Place in your scene to define named areas like "The Rusty Tavern" or "Dark Forest Path".
    ///
    /// Usage:
    /// 1. Create a GameObject with a trigger Collider (Box, Sphere, etc.)
    /// 2. Add this LocationZone component
    /// 3. Configure the location name and optional details/atmosphere
    /// 4. NPCs entering the zone will automatically update their location context
    ///
    /// Note: Requires a trigger Collider on this GameObject.
    /// The Collider will be auto-configured as a trigger if not already.
    /// </summary>
    [AddComponentMenu("LoreMind/Location Zone")]
    [HelpURL("https://peekgames.dev/docs/loremind-unity-sdk/context-system")]
    public class LocationZone : MonoBehaviour
    {
        #region Inspector Fields

        [Header("Location")]
        [Tooltip("Name of this location (e.g., 'The Rusty Anvil Tavern', 'Town Square')")]
        [SerializeField]
        private string _locationName = "";

        [Tooltip("Additional details about the location (e.g., 'Crowded, smoky, dim lighting')")]
        [TextArea(1, 3)]
        [SerializeField]
        private string _locationDetails = "";

        [Header("Environment (Optional)")]
        [Tooltip("Weather in this zone (e.g., 'clear', 'rainy', 'foggy') - leave empty to not override")]
        [SerializeField]
        private string _weather = "";

        [Tooltip("Atmosphere/mood in this zone (e.g., 'tense', 'festive', 'eerie') - leave empty to not override")]
        [SerializeField]
        private string _atmosphere = "";

        [Header("Custom Context (Optional)")]
        [Tooltip("Additional context key-value pairs to set when NPC enters this zone")]
        [SerializeField]
        private List<ContextEntry> _customContext = new List<ContextEntry>();

        [Header("Behavior")]
        [Tooltip("Clear the location when NPC exits this zone (otherwise location persists)")]
        [SerializeField]
        private bool _clearOnExit = false;

        [Tooltip("Priority for overlapping zones. Higher priority wins.")]
        [SerializeField]
        private int _priority = 0;

        #endregion

        #region Properties

        /// <summary>
        /// Name of this location.
        /// </summary>
        public string LocationName => _locationName;

        /// <summary>
        /// Details about this location.
        /// </summary>
        public string LocationDetails => _locationDetails;

        /// <summary>
        /// Weather in this zone.
        /// </summary>
        public string Weather => _weather;

        /// <summary>
        /// Atmosphere override for this zone.
        /// </summary>
        public string Atmosphere => _atmosphere;

        /// <summary>
        /// Priority for overlapping zones.
        /// </summary>
        public int Priority => _priority;

        /// <summary>
        /// Custom context entries for this zone.
        /// </summary>
        public IReadOnlyList<ContextEntry> CustomContext => _customContext;

        #endregion

        #region Unity Lifecycle

        private void Awake()
        {
            // Ensure collider is set as trigger
            var collider = GetComponent<Collider>();
            if (collider != null && !collider.isTrigger)
            {
                collider.isTrigger = true;
                LoreMindLogger.LogWarning(LogCategory.General, $"LocationZone: Collider on '{gameObject.name}' was not a trigger. Auto-configured as trigger.", this);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            // An NPC's sensing sphere is not the NPC standing in the zone
            if (IsSenseArea(other))
                return;

            // Look for LoreMindNPC on the entering object or its parents
            var npc = other.GetComponent<ILocationZoneReceiver>();
            if (npc == null)
                npc = other.GetComponentInParent<ILocationZoneReceiver>();

            if (npc != null)
            {
                npc.OnEnteredLocationZone(this);
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (!_clearOnExit) return;
            if (IsSenseArea(other)) return;

            var npc = other.GetComponent<ILocationZoneReceiver>();
            if (npc == null)
                npc = other.GetComponentInParent<ILocationZoneReceiver>();

            if (npc != null)
            {
                npc.OnExitedLocationZone(this);
            }
        }

        /// <summary>
        /// True for the trigger sphere LoreMindNPC creates for "Auto-Sense Nearby". It can
        /// be much larger than the NPC, so it must not move the NPC into or out of zones.
        /// </summary>
        internal static bool IsSenseArea(Collider other)
        {
            return other != null && other.GetComponent<SenseAreaListener>() != null;
        }

        #endregion

        #region Editor Visualization

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            DrawZoneGizmo(0.2f);
        }

        private void OnDrawGizmosSelected()
        {
            DrawZoneGizmo(0.5f);
        }

        private void DrawZoneGizmo(float alpha)
        {
            var collider = GetComponent<Collider>();
            if (collider == null) return;

            // Semi-transparent fill
            Gizmos.color = new Color(0.2f, 0.6f, 1f, alpha * 0.3f);
            Gizmos.matrix = transform.localToWorldMatrix;

            if (collider is BoxCollider box)
            {
                Gizmos.DrawCube(box.center, box.size);
                Gizmos.color = new Color(0.2f, 0.6f, 1f, alpha);
                Gizmos.DrawWireCube(box.center, box.size);
            }
            else if (collider is SphereCollider sphere)
            {
                Gizmos.DrawSphere(sphere.center, sphere.radius);
                Gizmos.color = new Color(0.2f, 0.6f, 1f, alpha);
                Gizmos.DrawWireSphere(sphere.center, sphere.radius);
            }
            else if (collider is CapsuleCollider capsule)
            {
                // Approximate capsule with spheres and cylinder
                Gizmos.DrawSphere(capsule.center + Vector3.up * (capsule.height / 2 - capsule.radius), capsule.radius);
                Gizmos.DrawSphere(capsule.center - Vector3.up * (capsule.height / 2 - capsule.radius), capsule.radius);
            }

            Gizmos.matrix = Matrix4x4.identity;

            // Draw label
            if (!string.IsNullOrEmpty(_locationName))
            {
                UnityEditor.Handles.Label(transform.position + Vector3.up * 2f, _locationName);
            }
        }
#endif

        #endregion
    }

    /// <summary>
    /// Key-value pair for custom context in a LocationZone.
    /// </summary>
    [Serializable]
    public class ContextEntry
    {
        [Tooltip("Context key (e.g., 'region', 'faction_territory', 'danger_level')")]
        public string key;

        [Tooltip("Context value")]
        public string value;
    }

    /// <summary>
    /// Interface for components that receive location zone events.
    /// Implemented by LoreMindNPC.
    /// </summary>
    public interface ILocationZoneReceiver
    {
        /// <summary>
        /// Called when entering a location zone.
        /// </summary>
        void OnEnteredLocationZone(LocationZone zone);

        /// <summary>
        /// Called when exiting a location zone (if zone has clearOnExit enabled).
        /// </summary>
        void OnExitedLocationZone(LocationZone zone);
    }
}
