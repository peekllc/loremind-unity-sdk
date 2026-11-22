namespace Peek.LoreMind.Cloud
{
    /// <summary>
    /// Defines how NPC requests are routed to the LoreMind API.
    /// The values are stored as numbers in the settings asset, so new modes are only
    /// ever appended.
    /// </summary>
    public enum TransportMode
    {
        /// <summary>
        /// Direct to LoreMind API using the Server Key from this project's UserSettings.
        /// Only works in Unity Editor - for rapid prototyping and testing.
        /// A game client build in this mode fails; a Dedicated Server build only warns.
        /// </summary>
        EditorDirect = 0,

        /// <summary>
        /// Routes requests through your backend URL.
        /// Your backend adds authentication and forwards to LoreMind API.
        /// Works in both Editor and production builds.
        /// </summary>
        CustomBackend = 1,

        /// <summary>
        /// Your code creates the transport and passes it to LoreMindNPC.SetTransport()
        /// (for example a CustomBackendTransport built at runtime, or your own
        /// <see cref="ILoreMindTransport"/>). The settings create no transport: an NPC
        /// with no transport set answers with CONFIG_ERROR. Builds in this mode are
        /// not blocked by the build check.
        /// </summary>
        SetInCode = 2
    }
}
