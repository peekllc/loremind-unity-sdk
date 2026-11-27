using System;
using Peek.LoreMind.Cloud.Data;
using Peek.LoreMind.Core;
using UnityEngine;

namespace Peek.LoreMind.Cloud
{
    /// <summary>
    /// Turns a failed HTTP call into the SDK's error response. One mapper, used by
    /// every built-in transport, so the same failure always gets the same
    /// <see cref="LoreMindErrorCodes"/> code. The server's own message is kept
    /// whenever its JSON body has one.
    ///
    /// <list type="table">
    /// <item><term>0 (no response)</term><description><see cref="LoreMindErrorCodes.RequestFailed"/> (timeout, DNS, dropped connection)</description></item>
    /// <item><term>400</term><description><see cref="LoreMindErrorCodes.UnknownKnowledgeTags"/> when the body's code says so, otherwise <see cref="LoreMindErrorCodes.ValidationError"/></description></item>
    /// <item><term>401</term><description><see cref="LoreMindErrorCodes.AuthFailed"/></description></item>
    /// <item><term>402</term><description><see cref="LoreMindErrorCodes.InsufficientCredits"/></description></item>
    /// <item><term>403</term><description><see cref="LoreMindErrorCodes.TermsNotAccepted"/>, <see cref="LoreMindErrorCodes.PlayerAssertionRequired"/> or <see cref="LoreMindErrorCodes.PlayerAssertionInvalid"/> when the body's code says so, otherwise <see cref="LoreMindErrorCodes.Forbidden"/></description></item>
    /// <item><term>404</term><description><see cref="LoreMindErrorCodes.EntityMindNotFound"/> or <see cref="LoreMindErrorCodes.NotFound"/></description></item>
    /// <item><term>429</term><description><see cref="LoreMindErrorCodes.RateLimited"/> with retryAfter</description></item>
    /// <item><term>503</term><description><see cref="LoreMindErrorCodes.LoreUnavailable"/> or <see cref="LoreMindErrorCodes.ServiceUnavailable"/> with retryAfter</description></item>
    /// <item><term>other 5xx</term><description><see cref="LoreMindErrorCodes.ServerError"/></description></item>
    /// <item><term>anything else</term><description><see cref="LoreMindErrorCodes.RequestFailed"/></description></item>
    /// </list>
    /// </summary>
    internal static class LoreMindHttpErrors
    {
        /// <summary>
        /// Used for a 429 when neither the Retry-After header nor the body says how long to wait.
        /// </summary>
        internal const int DefaultRateLimitRetryAfterSeconds = 60;

        private const string EntityMindNotFoundServerError = "Entity Mind not found";
        private const int MaxRawBodyInMessage = 200;

        /// <summary>The JSON error body LoreMind returns: { error, code, message, retryAfter }.</summary>
        [Serializable]
        internal sealed class ErrorBody
        {
            public string error;
            public string code;
            public string message;
            public int retryAfter;
        }

        /// <summary>
        /// Maps a failed call to an error response.
        /// </summary>
        /// <param name="status">HTTP status code, or 0 when no response arrived</param>
        /// <param name="body">Response body text, or null</param>
        /// <param name="retryAfterHeader">The Retry-After header, or null</param>
        /// <param name="transportError">UnityWebRequest.error, used when there is no better message</param>
        /// <param name="now">Current time, for an HTTP-date Retry-After</param>
        public static NPCResponse Map(long status, string body, string retryAfterHeader, string transportError, DateTimeOffset now)
        {
            return MapAttempt(status, body, retryAfterHeader, transportError, now, false).Response;
        }

        /// <summary>
        /// Maps a failed call to a retry-policy attempt. For a 503 the attempt also
        /// records whether the server sent Retry-After at all.
        /// </summary>
        /// <param name="keepKnownCodes">
        /// True for a custom backend: if its JSON body's <c>error</c> is already one of the
        /// SDK's <see cref="LoreMindErrorCodes"/>, that code and message are kept as they are.
        /// </param>
        public static LoreMindRequestPolicy.Attempt MapAttempt(
            long status, string body, string retryAfterHeader, string transportError,
            DateTimeOffset now, bool keepKnownCodes)
        {
            ErrorBody parsed = Parse(body);
            string serverMessage = FirstNonEmpty(parsed?.message, parsed?.error, RawBodyIfShort(body, parsed));

            bool hasRetryAfter = LoreMindRequestPolicy.TryReadRetryAfter(
                retryAfterHeader, parsed?.retryAfter ?? 0, now, out int retryAfter);

            if (keepKnownCodes && parsed != null && LoreMindErrorCodes.IsKnown(parsed.error))
            {
                var kept = Error(parsed.error, FirstNonEmpty(parsed.message, DefaultMessage(status, transportError)),
                    hasRetryAfter ? retryAfter : 0);
                return new LoreMindRequestPolicy.Attempt(status, kept, status == 503 && hasRetryAfter ? retryAfter : (int?)null);
            }

            NPCResponse response;
            int? attemptRetryAfter = null;

            switch (status)
            {
                case 400:
                    // Every requested activeKnowledgeTag is unknown to the Entity Mind:
                    // no reply was generated and nothing was charged.
                    response = string.Equals(parsed?.code, LoreMindErrorCodes.UnknownKnowledgeTags, StringComparison.Ordinal)
                        ? Error(LoreMindErrorCodes.UnknownKnowledgeTags,
                            serverMessage ?? "None of the requested active knowledge tags exist on this Entity Mind.")
                        : Error(LoreMindErrorCodes.ValidationError, serverMessage ?? "Validation error");
                    break;
                case 401:
                    response = Error(LoreMindErrorCodes.AuthFailed, serverMessage ?? "Authentication failed");
                    break;
                case 402:
                    response = Error(LoreMindErrorCodes.InsufficientCredits, serverMessage ?? "Insufficient credits");
                    break;
                case 403:
                    response = Error(Map403Code(parsed?.code), serverMessage ?? "Access denied");
                    break;
                case 404:
                    response = Error(
                        string.Equals(parsed?.error, EntityMindNotFoundServerError, StringComparison.OrdinalIgnoreCase)
                            ? LoreMindErrorCodes.EntityMindNotFound
                            : LoreMindErrorCodes.NotFound,
                        serverMessage ?? "Not found");
                    break;
                case 429:
                {
                    int wait = hasRetryAfter ? retryAfter : DefaultRateLimitRetryAfterSeconds;
                    response = Error(LoreMindErrorCodes.RateLimited, $"Rate limit exceeded. Retry after {wait}s", wait);
                    break;
                }
                case 503:
                {
                    var bodyResponse = parsed == null ? null : new NPCResponse { error = parsed.error, message = parsed.message };
                    response = LoreMindRequestPolicy.MapServiceUnavailable(bodyResponse, hasRetryAfter ? retryAfter : 0);
                    attemptRetryAfter = hasRetryAfter ? retryAfter : (int?)null;
                    break;
                }
                default:
                    if (status >= 500 && status < 600)
                        response = Error(LoreMindErrorCodes.ServerError, serverMessage ?? DefaultMessage(status, transportError));
                    else
                        response = Error(LoreMindErrorCodes.RequestFailed, serverMessage ?? DefaultMessage(status, transportError));
                    break;
            }

            return new LoreMindRequestPolicy.Attempt(status, response, attemptRetryAfter);
        }

        /// <summary>
        /// The SDK code for a 403: the body's own code when it is one of the 403 codes
        /// the SDK knows, otherwise <see cref="LoreMindErrorCodes.Forbidden"/>.
        /// </summary>
        private static string Map403Code(string bodyCode)
        {
            switch (bodyCode)
            {
                case LoreMindErrorCodes.TermsNotAccepted:
                case LoreMindErrorCodes.PlayerAssertionRequired:
                case LoreMindErrorCodes.PlayerAssertionInvalid:
                    return bodyCode;
                default:
                    return LoreMindErrorCodes.Forbidden;
            }
        }

        /// <summary>
        /// Logs a failed call the same way for every transport: an error (shown at the
        /// default Errors log level), except the failures that clear up on their own
        /// (rate limit, lore or AI service briefly unavailable), which are warnings.
        /// </summary>
        internal static void LogFailure(string source, long status, NPCResponse response)
        {
            string line = $"[{source}] HTTP {status} {response?.error}: {response?.message}";
            if (response != null &&
                (response.error == LoreMindErrorCodes.RateLimited ||
                 response.error == LoreMindErrorCodes.LoreUnavailable ||
                 response.error == LoreMindErrorCodes.ServiceUnavailable))
            {
                LoreMindLogger.LogWarning(LogCategory.Lore, $"{line} (Retry-After: {response.retryAfter}s)");
            }
            else
            {
                LoreMindLogger.LogError(LogCategory.Lore, line);
            }
        }

        /// <summary>
        /// The human-readable message in a LoreMind error body (message, else error,
        /// else a short non-JSON body), or null when there is none.
        /// </summary>
        internal static string ServerMessage(string body)
        {
            ErrorBody parsed = Parse(body);
            return FirstNonEmpty(parsed?.message, parsed?.error, RawBodyIfShort(body, parsed));
        }

        /// <summary>The <c>code</c> field of a LoreMind error body, or null.</summary>
        internal static string ServerCode(string body)
        {
            return Parse(body)?.code;
        }

        /// <summary>
        /// Shortens <paramref name="text"/> for a log line, so a log never carries a
        /// whole response body.
        /// </summary>
        internal static string TruncateForLog(string text, int maxLength = MaxRawBodyInMessage)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= maxLength)
                return text ?? "";
            return text.Substring(0, maxLength) + $"... ({text.Length} chars)";
        }

        private static ErrorBody Parse(string body)
        {
            if (string.IsNullOrWhiteSpace(body))
                return null;

            string trimmed = body.TrimStart();
            if (!trimmed.StartsWith("{", StringComparison.Ordinal))
                return null;

            try
            {
                return JsonUtility.FromJson<ErrorBody>(body);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        private static string RawBodyIfShort(string body, ErrorBody parsed)
        {
            if (parsed != null || string.IsNullOrWhiteSpace(body))
                return null;
            string trimmed = body.Trim();
            return trimmed.Length <= MaxRawBodyInMessage ? trimmed : null;
        }

        private static string DefaultMessage(long status, string transportError)
        {
            if (status <= 0)
                return string.IsNullOrEmpty(transportError) ? "No response from the server" : transportError;
            return string.IsNullOrEmpty(transportError) ? $"HTTP {status}" : $"HTTP {status}: {transportError}";
        }

        private static string FirstNonEmpty(params string[] values)
        {
            foreach (var value in values)
            {
                if (!string.IsNullOrEmpty(value))
                    return value;
            }
            return null;
        }

        private static NPCResponse Error(string code, string message, int retryAfter = 0)
        {
            return new NPCResponse
            {
                success = false,
                error = code,
                message = message,
                retryAfter = retryAfter
            };
        }
    }
}
