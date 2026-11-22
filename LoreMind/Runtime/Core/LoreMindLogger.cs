using System;
using UnityEngine;

namespace Peek.LoreMind.Core
{
    /// <summary>
    /// Logging levels for LoreMind system
    /// </summary>
    public enum LogLevel
    {
        None = 0,      // No logging
        Errors = 1,    // Only errors
        Warnings = 2,  // Errors + Warnings
        SpeechToText = 3,  // Errors + Warnings + Services (Speech-To-Text debugging)
        Voice = 3,         // Alias for SpeechToText
        All = 4        // Everything (for debugging)
    }

    /// <summary>
    /// Logging categories for different LoreMind components
    /// </summary>
    public enum LogCategory
    {
        General,
        Audio,
        Network,
        Services,
        SpeechToText,  // Speech-To-Text transcription
        Voice,         // Voice input
        Lore,          // Lore Intelligence (EntityMind, LoreService)
        Editor,
        Setup
    }

    /// <summary>
    /// Centralized logging utility for LoreMind system.
    /// Reads log level from LoreMindProjectSettings.
    /// </summary>
    public static class LoreMindLogger
    {
        private const string LOG_PREFIX = "[LoreMind]";
        private static LogLevel? _cachedLogLevel;

        /// <summary>
        /// When set, used instead of the project setting. Lets the SDK's own tests run
        /// with a fixed level; not meant for game code.
        /// </summary>
        internal static LogLevel? LevelOverride { get; set; }

        /// <summary>
        /// Get the current log level from project settings
        /// </summary>
        private static LogLevel GetLogLevel()
        {
            if (LevelOverride.HasValue)
                return LevelOverride.Value;

            if (!_cachedLogLevel.HasValue)
            {
                var projectSettings = LoreMindProjectSettings.Instance;
                _cachedLogLevel = projectSettings != null
                    ? projectSettings.defaultLogLevel
                    : LogLevel.Warnings;
            }
            return _cachedLogLevel.Value;
        }

        /// <summary>
        /// Reset the cached log level. Called automatically when the project settings
        /// change (Control Panel, Inspector, or loading the settings asset).
        /// </summary>
        public static void RefreshLogLevel()
        {
            _cachedLogLevel = null;
        }

        /// <summary>
        /// Player-facing content (what the player said, what the NPC replied, voice
        /// transcripts) for a log line: the text itself in the Editor and development
        /// builds, only its length in release builds, so release logs never hold
        /// conversation content.
        /// https://docs.unity3d.com/ScriptReference/Debug-isDebugBuild.html
        /// </summary>
        public static string Content(string text)
        {
            if (text == null)
                return "";
            return Debug.isDebugBuild ? text : $"[{text.Length} chars]";
        }

        /// <summary>
        /// Check if a message should be logged based on level and category
        /// </summary>
        private static bool ShouldLog(LogLevel level, LogCategory category)
        {
            var currentLevel = GetLogLevel();

            // None = no logging
            if (currentLevel == LogLevel.None)
                return false;

            // Errors = only error messages
            if (currentLevel == LogLevel.Errors)
                return level == LogLevel.Errors;

            // Warnings = errors + warnings
            if (currentLevel == LogLevel.Warnings)
                return level == LogLevel.Errors || level == LogLevel.Warnings;

            // SpeechToText/Voice = errors + warnings + SpeechToText/Voice category debug logs
            if (currentLevel == LogLevel.SpeechToText || currentLevel == LogLevel.Voice)
            {
                if (level == LogLevel.Errors || level == LogLevel.Warnings)
                    return true;
                return category == LogCategory.SpeechToText ||
                       category == LogCategory.Voice ||
                       category == LogCategory.Audio;
            }

            // All = everything
            return true;
        }

        /// <summary>
        /// Format the log message with prefix and category
        /// </summary>
        private static string FormatMessage(LogCategory category, string message)
        {
            return $"{LOG_PREFIX} [{category}] {message}";
        }

        // Main logging methods

        /// <summary>
        /// Log an error message
        /// </summary>
        public static void LogError(LogCategory category, string message)
        {
            if (ShouldLog(LogLevel.Errors, category))
            {
                Debug.LogError(FormatMessage(category, message));
            }
        }

        /// <summary>
        /// Log an error message with context object
        /// </summary>
        public static void LogError(LogCategory category, string message, UnityEngine.Object context)
        {
            if (ShouldLog(LogLevel.Errors, category))
            {
                Debug.LogError(FormatMessage(category, message), context);
            }
        }

        /// <summary>
        /// Log a warning message
        /// </summary>
        public static void LogWarning(LogCategory category, string message)
        {
            if (ShouldLog(LogLevel.Warnings, category))
            {
                Debug.LogWarning(FormatMessage(category, message));
            }
        }

        /// <summary>
        /// Log a warning message with context object
        /// </summary>
        public static void LogWarning(LogCategory category, string message, UnityEngine.Object context)
        {
            if (ShouldLog(LogLevel.Warnings, category))
            {
                Debug.LogWarning(FormatMessage(category, message), context);
            }
        }

        /// <summary>
        /// Log a debug message
        /// </summary>
        public static void LogDebug(LogCategory category, string message)
        {
            if (ShouldLog(LogLevel.All, category))
            {
                Debug.Log(FormatMessage(category, message));
            }
        }

        /// <summary>
        /// Log a debug message with context object
        /// </summary>
        public static void LogDebug(LogCategory category, string message, UnityEngine.Object context)
        {
            if (ShouldLog(LogLevel.All, category))
            {
                Debug.Log(FormatMessage(category, message), context);
            }
        }

        /// <summary>
        /// Generic log method with custom level
        /// </summary>
        public static void Log(LogLevel level, LogCategory category, string message)
        {
            if (ShouldLog(level, category))
            {
                switch (level)
                {
                    case LogLevel.Errors:
                        Debug.LogError(FormatMessage(category, message));
                        break;
                    case LogLevel.Warnings:
                        Debug.LogWarning(FormatMessage(category, message));
                        break;
                    default:
                        Debug.Log(FormatMessage(category, message));
                        break;
                }
            }
        }

        // Special logging methods for common scenarios

        /// <summary>
        /// Log audio analysis events such as voice detection, recording start/stop.
        /// </summary>
        /// <param name="message">Audio analysis message to log</param>
        public static void LogAudioAnalysis(string message)
        {
            if (ShouldLog(LogLevel.All, LogCategory.Audio))
            {
                Debug.Log(FormatMessage(LogCategory.Audio, message));
            }
        }

        /// <summary>
        /// Log microphone device change events (device selection, device refresh).
        /// </summary>
        /// <param name="message">Device change message to log</param>
        public static void LogDeviceChange(string message)
        {
            if (ShouldLog(LogLevel.All, LogCategory.Audio))
            {
                Debug.Log(FormatMessage(LogCategory.Audio, message));
            }
        }

        /// <summary>
        /// Log component initialization events for tracking system startup.
        /// </summary>
        /// <param name="category">Log category for this initialization event</param>
        /// <param name="message">Initialization message to log</param>
        public static void LogInitialization(LogCategory category, string message)
        {
            if (ShouldLog(LogLevel.All, category))
            {
                Debug.Log(FormatMessage(category, message));
            }
        }
    }
}
