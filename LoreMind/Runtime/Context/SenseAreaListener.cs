using UnityEngine;

namespace Peek.LoreMind.Context
{
    /// <summary>
    /// Lightweight trigger listener for NPC proximity detection.
    /// Attached to a child GameObject with a trigger collider.
    ///
    /// Architecture: Event-driven, zero polling, zero allocations.
    /// Per Unity best practices, trigger colliders are preferred for persistent
    /// proximity detection over Physics.Overlap polling.
    ///
    /// This component is created programmatically by LoreMindNPC when
    /// "Auto-Sense Nearby" is enabled. It should not be added manually.
    /// </summary>
    [AddComponentMenu("")] // Hidden from Add Component menu - created programmatically
    public class SenseAreaListener : MonoBehaviour
    {
        private IContextSenseReceiver _receiver;
        private LayerMask _senseLayers;
        private bool _initialized;

        /// <summary>
        /// Initialize this listener with an owner and layer mask.
        /// Called by LoreMindNPC during setup.
        /// </summary>
        /// <param name="receiver">The component that receives sense events</param>
        /// <param name="senseLayers">Layer mask for filtering detected objects</param>
        public void Initialize(IContextSenseReceiver receiver, LayerMask senseLayers)
        {
            _receiver = receiver;
            _senseLayers = senseLayers;
            _initialized = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!_initialized || _receiver == null) return;
            if (!IsInLayerMask(other.gameObject.layer)) return;

            // Look for ContextTag on the object or its parents
            var tag = other.GetComponent<ContextTag>();
            if (tag == null)
                tag = other.GetComponentInParent<ContextTag>();

            if (tag != null && !IsOwnTag(OwnerTransform, tag))
            {
                _receiver.OnContextEntityEntered(tag);
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (!_initialized || _receiver == null) return;

            // Look for ContextTag on the object or its parents
            var tag = other.GetComponent<ContextTag>();
            if (tag == null)
                tag = other.GetComponentInParent<ContextTag>();

            if (tag != null && !IsOwnTag(OwnerTransform, tag))
            {
                _receiver.OnContextEntityExited(tag);
            }
        }

        private Transform OwnerTransform => (_receiver as Component) != null ? ((Component)_receiver).transform : null;

        /// <summary>
        /// True when <paramref name="tag"/> belongs to the sensing NPC itself (its own
        /// ContextTag or one on its children), which must never be reported as "nearby".
        /// </summary>
        internal static bool IsOwnTag(Transform owner, ContextTag tag)
        {
            if (owner == null || tag == null)
                return false;
            return tag.transform == owner || tag.transform.IsChildOf(owner);
        }

        private bool IsInLayerMask(int layer)
        {
            return (_senseLayers.value & (1 << layer)) != 0;
        }

        private void OnDestroy()
        {
            _receiver = null;
            _initialized = false;
        }
    }

    /// <summary>
    /// Interface for components that receive context sensing events.
    /// Implemented by LoreMindNPC to receive nearby entity notifications.
    /// </summary>
    public interface IContextSenseReceiver
    {
        /// <summary>
        /// Called when a ContextTag-marked entity enters the sense area.
        /// </summary>
        void OnContextEntityEntered(ContextTag entity);

        /// <summary>
        /// Called when a ContextTag-marked entity exits the sense area.
        /// </summary>
        void OnContextEntityExited(ContextTag entity);
    }
}
