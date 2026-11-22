#if UNITY_EDITOR
namespace Peek.LoreMind.Editor
{
    /// <summary>
    /// The one place Editor tools (Control Panel, NPC and Entity Mind inspectors,
    /// Scanner) create their LoreMind API clients. The base URL always comes from
    /// <see cref="LoreMindProjectSettings.GetBaseUrl"/>, which validates the override
    /// and falls back to production, so the Editor API key is only ever sent to an
    /// allowed address. The client constructors validate the URL as well.
    /// </summary>
    internal static class LoreMindEditorClients
    {
        /// <summary>
        /// A client for the Editor API, or null when the settings are missing or no
        /// valid Editor API key is set.
        /// </summary>
        internal static EditorApiClient CreateEditorApiClient(LoreMindProjectSettings settings)
        {
            if (settings == null || !settings.IsEditorConfigured)
                return null;
            return new EditorApiClient(settings.GetBaseUrl(), settings.EditorApiKey);
        }

        /// <summary>
        /// A client for the Scanner API, or null when the settings are missing or no
        /// valid Editor API key is set.
        /// </summary>
        internal static ScannerApiClient CreateScannerApiClient(LoreMindProjectSettings settings)
        {
            if (settings == null || !settings.IsEditorConfigured)
                return null;
            return new ScannerApiClient(settings.GetBaseUrl(), settings.EditorApiKey);
        }
    }
}
#endif
