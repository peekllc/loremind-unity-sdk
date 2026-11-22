using System;

namespace Peek.LoreMind.Cloud.Data
{
    /// <summary>
    /// Project-level intelligence settings from the cloud.
    /// </summary>
    [Serializable]
    public class ProjectSettingsInfo
    {
        public string projectName;
        public bool longTermMemoryEnabled;
        public int maxSessionLength;
        public int maxSessionTokens;
        public bool enhancedMemoryRetrieval;
    }

    /// <summary>
    /// Response wrapper for fetching project settings.
    /// </summary>
    [Serializable]
    public class ProjectSettingsResponse
    {
        public bool success;
        public ProjectSettingsInfo settings;
        public string error;
        public string message;
    }
}
