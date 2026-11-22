using System;
using System.Collections.Generic;

namespace Peek.LoreMind.Context
{
    /// <summary>
    /// Singleton manager for shared world state that affects all NPCs.
    /// Use this for global context like time of day and world events.
    ///
    /// No setup required — just call Instance from anywhere:
    ///   GlobalContextManager.Instance.SetTimeOfDay("dusk");
    ///   GlobalContextManager.Instance.AddWorldEvent("The king has been assassinated!");
    ///   GlobalContextManager.Instance.SetCustom("war_status", "active");
    ///
    /// NPCs with "Sync Global Context" enabled will automatically use these values.
    /// </summary>
    public class GlobalContextManager
    {
        #region Singleton

        private static GlobalContextManager _instance;

        /// <summary>
        /// Singleton instance. Created automatically on first access.
        /// </summary>
        public static GlobalContextManager Instance
        {
            get => _instance ??= new GlobalContextManager();
            set => _instance = value;
        }

        #endregion

        #region Time

        private string _timeOfDay = "";

        /// <summary>
        /// Current time of day label.
        /// </summary>
        public string TimeOfDay => _timeOfDay;

        /// <summary>
        /// Set the current time of day.
        /// </summary>
        public void SetTimeOfDay(string time)
        {
            if (_timeOfDay != time)
            {
                _timeOfDay = time;
                NotifyContextChanged();
            }
        }

        #endregion

        #region World Events

        private readonly List<string> _recentWorldEvents = new List<string>();
        private int _maxWorldEvents = 10;

        /// <summary>
        /// Maximum number of world events to keep (default: 10).
        /// </summary>
        public int MaxWorldEvents
        {
            get => _maxWorldEvents;
            set => _maxWorldEvents = Math.Max(1, value);
        }

        /// <summary>
        /// Recent world events, newest first.
        /// </summary>
        public IReadOnlyList<string> RecentWorldEvents => _recentWorldEvents;

        /// <summary>
        /// Add a world event that NPCs will know about.
        /// </summary>
        public void AddWorldEvent(string eventDescription)
        {
            if (string.IsNullOrEmpty(eventDescription)) return;

            _recentWorldEvents.Insert(0, eventDescription);

            // Trim to max size
            while (_recentWorldEvents.Count > _maxWorldEvents)
            {
                _recentWorldEvents.RemoveAt(_recentWorldEvents.Count - 1);
            }

            NotifyContextChanged();
        }

        /// <summary>
        /// Clear all world events.
        /// </summary>
        public void ClearWorldEvents()
        {
            _recentWorldEvents.Clear();
            NotifyContextChanged();
        }

        #endregion

        #region Custom Global Context

        private readonly List<CustomContextEntry> _customContext = new List<CustomContextEntry>();

        public class CustomContextEntry
        {
            public string key;
            public string value;
        }

        /// <summary>
        /// Get all custom context entries.
        /// </summary>
        public IReadOnlyList<CustomContextEntry> CustomContext => _customContext;

        /// <summary>
        /// Set a custom global context value.
        /// </summary>
        public void SetCustom(string key, string value)
        {
            if (string.IsNullOrEmpty(key)) return;

            var existing = _customContext.Find(e => e.key == key);
            if (existing != null)
            {
                if (existing.value != value)
                {
                    existing.value = value;
                    NotifyContextChanged();
                }
            }
            else
            {
                _customContext.Add(new CustomContextEntry { key = key, value = value });
                NotifyContextChanged();
            }
        }

        /// <summary>
        /// Get a custom global context value.
        /// </summary>
        public string GetCustom(string key)
        {
            return _customContext.Find(e => e.key == key)?.value;
        }

        /// <summary>
        /// Remove a custom global context value.
        /// </summary>
        public void RemoveCustom(string key)
        {
            int removed = _customContext.RemoveAll(e => e.key == key);
            if (removed > 0)
                NotifyContextChanged();
        }

        #endregion

        #region Events

        /// <summary>
        /// Event fired when any global context value changes.
        /// Subscribe to this for reactive updates.
        /// </summary>
        public event Action OnContextChanged;

        private void NotifyContextChanged()
        {
            OnContextChanged?.Invoke();
        }

        #endregion

        #region Utility Methods

        /// <summary>
        /// Check if any global context is set.
        /// </summary>
        public bool HasAnyContext()
        {
            return !string.IsNullOrEmpty(_timeOfDay) ||
                   _recentWorldEvents.Count > 0 ||
                   _customContext.Count > 0;
        }

        /// <summary>
        /// Reset all global context to defaults.
        /// </summary>
        public void ResetAll()
        {
            _timeOfDay = "";
            _recentWorldEvents.Clear();
            _customContext.Clear();
            NotifyContextChanged();
        }

        #endregion
    }
}
