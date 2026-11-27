namespace Peek.LoreMind.Cloud
{
    /// <summary>
    /// Error codes the SDK puts in <see cref="Data.NPCResponse.error"/> when a request fails.
    /// Compare against these constants instead of string literals.
    ///
    /// An error response never carries NPC dialogue: <see cref="Data.NPCResponse.response"/>
    /// is empty, and the SDK never substitutes a canned or fallback line.
    /// </summary>
    public static class LoreMindErrorCodes
    {
        /// <summary>
        /// The SDK is not set up for this call: no transport (for example EditorDirect in a
        /// player build, or no backend URL), no Entity Mind ID, or in the Editor no Server
        /// API key or test player.
        /// </summary>
        public const string ConfigError = "CONFIG_ERROR";

        /// <summary>
        /// The request was rejected as invalid (HTTP 400), or the SDK refused to send it
        /// (for example a null, blank or over-long knowledge tag).
        /// </summary>
        public const string ValidationError = "VALIDATION_ERROR";

        /// <summary>The API key was rejected (HTTP 401).</summary>
        public const string AuthFailed = "AUTH_FAILED";

        /// <summary>The project is out of credits (HTTP 402).</summary>
        public const string InsufficientCredits = "INSUFFICIENT_CREDITS";

        /// <summary>Too many requests (HTTP 429). Wait <see cref="Data.NPCResponse.retryAfter"/> seconds.</summary>
        public const string RateLimited = "RATE_LIMITED";

        /// <summary>
        /// The NPC's lore is unavailable right now (HTTP 503 "Lore unavailable").
        /// LoreMind never answers without lore, so it fails the call instead and
        /// refunds the credits. The SDK has already retried as the server asked
        /// (see <see cref="LoreMindRequestPolicy"/>); show the player a "try again"
        /// state, never a made-up line.
        /// </summary>
        public const string LoreUnavailable = "LORE_UNAVAILABLE";

        /// <summary>The AI service failed to generate a reply (HTTP 503). Credits are refunded.</summary>
        public const string ServiceUnavailable = "SERVICE_UNAVAILABLE";

        /// <summary>
        /// The request got no usable response: no connection, or no reply within
        /// <see cref="LoreMindRequestPolicy.RequestTimeoutSeconds"/> ("Request timeout"),
        /// or an HTTP status the SDK has no specific code for.
        /// </summary>
        public const string RequestFailed = "REQUEST_FAILED";

        /// <summary>The request could not be sent (an exception in the transport).</summary>
        public const string TransportError = "TRANSPORT_ERROR";

        /// <summary>CustomBackendTransport: the backend could not be reached.</summary>
        public const string ConnectionError = "CONNECTION_ERROR";

        /// <summary>
        /// Kept for compatibility; no longer produced. HTTP errors from a custom backend
        /// are mapped by status like LoreMind's own (VALIDATION_ERROR, AUTH_FAILED,
        /// RATE_LIMITED, SERVER_ERROR ...).
        /// </summary>
        public const string HttpError = "HTTP_ERROR";

        /// <summary>CustomBackendTransport: the backend returned a body that is not valid NPCResponse JSON.</summary>
        public const string ParseError = "PARSE_ERROR";

        /// <summary>
        /// The key is valid but not allowed to make this call (HTTP 403), for example
        /// an Editor key (sk_editor_*) used for NPC interactions.
        /// </summary>
        public const string Forbidden = "FORBIDDEN";

        /// <summary>
        /// HTTP 403: a team owner or admin must sign in to the LoreMind dashboard and
        /// accept the updated Terms of Service before the key works again.
        /// </summary>
        public const string TermsNotAccepted = "TERMS_NOT_ACCEPTED";

        /// <summary>
        /// HTTP 403: the project requires signed players, and this long-term memory
        /// request (memory.retrieve true) has no <see cref="Data.NPCRespondRequest.playerAssertion"/>.
        /// No reply was generated and nothing was charged. Your server must sign the player
        /// and send the token with the request; retrying the same request fails the same way.
        /// </summary>
        public const string PlayerAssertionRequired = "PLAYER_ASSERTION_REQUIRED";

        /// <summary>
        /// HTTP 403: the <see cref="Data.NPCRespondRequest.playerAssertion"/> was refused
        /// (malformed, expired, valid for more than 1 hour, signed with another secret, or
        /// for another player). No reply was generated and nothing was charged. Get a new
        /// token from your server, signed for this playerId with the current signing secret;
        /// retrying with the same token fails the same way.
        /// </summary>
        public const string PlayerAssertionInvalid = "PLAYER_ASSERTION_INVALID";

        /// <summary>HTTP 404: the Entity Mind ID does not exist in this project.</summary>
        public const string EntityMindNotFound = "ENTITY_MIND_NOT_FOUND";

        /// <summary>HTTP 404 for anything other than a missing Entity Mind (for example the project).</summary>
        public const string NotFound = "NOT_FOUND";

        /// <summary>An unexpected server error (HTTP 5xx other than 503).</summary>
        public const string ServerError = "SERVER_ERROR";

        /// <summary>
        /// The response was larger than <see cref="LoreMindRequestPolicy.MaxResponseBytes"/>,
        /// so the SDK stopped reading it.
        /// </summary>
        public const string ResponseTooLarge = "RESPONSE_TOO_LARGE";

        /// <summary>LoreMindNPC.RespondAsync was called while the NPC was still answering a previous request.</summary>
        public const string Busy = "BUSY";

        /// <summary>LoreMindNPC.RespondAsync was called with null or empty player text.</summary>
        public const string EmptyText = "EMPTY_TEXT";

        /// <summary>
        /// The request was cancelled: the NPC was destroyed, the application quit,
        /// or the caller's CancellationToken was cancelled. No reply was produced.
        /// </summary>
        public const string Cancelled = "CANCELLED";

        /// <summary>
        /// HTTP 400: none of the request's <see cref="Data.NPCRespondRequest.activeKnowledgeTags"/>
        /// exist on the Entity Mind, so the NPC would have no lore to answer from. No reply
        /// was generated and nothing was charged. <see cref="Data.NPCResponse.message"/> names
        /// the unknown tags. Fix the tags (for example one renamed or removed in the
        /// dashboard): retrying the same request fails the same way. When only some tags
        /// are unknown, the NPC answers from the known ones and the rest are reported in
        /// <see cref="Data.ResponseMetadata.warnings"/>.
        /// </summary>
        public const string UnknownKnowledgeTags = "UNKNOWN_KNOWLEDGE_TAGS";

        /// <summary>
        /// Returns true if <paramref name="code"/> is one of the SDK's error codes.
        /// Used to keep a custom backend's code when it already speaks the SDK's language.
        /// </summary>
        public static bool IsKnown(string code)
        {
            switch (code)
            {
                case ConfigError:
                case ValidationError:
                case AuthFailed:
                case InsufficientCredits:
                case RateLimited:
                case LoreUnavailable:
                case ServiceUnavailable:
                case RequestFailed:
                case TransportError:
                case ConnectionError:
                case HttpError:
                case ParseError:
                case Forbidden:
                case TermsNotAccepted:
                case PlayerAssertionRequired:
                case PlayerAssertionInvalid:
                case EntityMindNotFound:
                case NotFound:
                case ServerError:
                case ResponseTooLarge:
                case Busy:
                case EmptyText:
                case Cancelled:
                case UnknownKnowledgeTags:
                    return true;
                default:
                    return false;
            }
        }
    }
}
