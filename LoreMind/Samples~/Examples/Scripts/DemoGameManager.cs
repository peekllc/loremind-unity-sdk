using UnityEngine;
using Peek.LoreMind.Context;
using Peek.LoreMind.Core;

namespace Peek.LoreMind.Examples
{
    /// <summary>
    /// Demo showing how game systems push GLOBAL context.
    /// This simulates your day/night cycle and story systems.
    ///
    /// NPC-specific context is handled by DemoContextProvider on each NPC.
    /// </summary>
    public class DemoGameManager : MonoBehaviour
    {
        [Header("Global Context (affects ALL NPCs)")]
        [Tooltip("From your day/night cycle system")]
        [SerializeField] private string _timeOfDay = "late evening";

        [Tooltip("From your story system - major events everyone knows")]
        [SerializeField] private string[] _worldEvents = new string[]
        {
            "Security breach detected in Sector 7 two hours ago",
            "All checkpoints operating under heightened alert",
            "Only those with valid ID are to be permitted access"
        };

        private void Start()
        {
            PushGlobalContext();
        }

        private void PushGlobalContext()
        {
            var global = GlobalContextManager.Instance;
            if (global == null)
            {
                LoreMindLogger.LogWarning(LogCategory.General, "DemoGameManager: No GlobalContextManager found.");
                return;
            }

            global.SetTimeOfDay(_timeOfDay);

            foreach (var evt in _worldEvents)
                global.AddWorldEvent(evt);

            LoreMindLogger.LogDebug(LogCategory.General, "DemoGameManager: Global context set (time of day, world events).");
        }
    }
}
