using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Peek.LoreMind.Core;
using Peek.LoreMind.Cloud.Data;

namespace Peek.LoreMind.Cloud
{
    /// <summary>
    /// How the SDK waits for, and retries, LoreMind API calls.
    ///
    /// The first NPC request after a period of inactivity can take minutes.
    /// LoreMind never answers without the NPC's lore: when the lore is unavailable,
    /// it answers HTTP 503 with a <c>Retry-After</c> header and refunds the credits.
    ///
    /// Policy:
    /// <list type="bullet">
    /// <item>One client timeout, <see cref="RequestTimeoutSeconds"/> (600 s).</item>
    /// <item>A 503 that carries Retry-After is retried after exactly that delay,
    /// at most <see cref="MaxAttempts"/> attempts in all.</item>
    /// <item>Anything else (other errors, timeouts, dropped connections, or a Retry-After
    /// longer than <see cref="MaxRetryAfterSeconds"/>) is returned to the game as a clear error.
    /// An error never carries substitute dialogue.</item>
    /// </list>
    /// </summary>
    public static class LoreMindRequestPolicy
    {
        /// <summary>
        /// Client timeout, in seconds, for every call to the LoreMind API (NPC interact and
        /// the Editor APIs). Use at least 600 s for every timeout between your game and
        /// LoreMind. Sets <c>UnityWebRequest.timeout</c>.
        /// </summary>
        public const int RequestTimeoutSeconds = 600;

        /// <summary>
        /// Total attempts for one NPC request (the first try plus up to two retries).
        /// </summary>
        public const int MaxAttempts = 3;

        /// <summary>
        /// Longest server-requested wait the SDK sleeps through before retrying on its own.
        /// A longer Retry-After is returned to the game in <see cref="NPCResponse.retryAfter"/>
        /// instead, so an NPC is never silently stuck.
        /// </summary>
        public const int MaxRetryAfterSeconds = 25;

        /// <summary>
        /// Largest NPC response body the SDK reads, in bytes (1 MiB). A larger download
        /// is aborted with <see cref="LoreMindErrorCodes.ResponseTooLarge"/>.
        /// </summary>
        public const long MaxResponseBytes = 1024 * 1024;

        private const int ServiceUnavailableStatus = 503;
        private const string LoreUnavailableServerError = "Lore unavailable";

        private static readonly string[] HttpDateFormats =
        {
            // IMF-fixdate, then the two obsolete HTTP-date formats
            "ddd, dd MMM yyyy HH':'mm':'ss 'GMT'",
            "dddd, dd-MMM-yy HH':'mm':'ss 'GMT'",
            "ddd MMM d HH':'mm':'ss yyyy",
        };

        /// <summary>
        /// The result of one HTTP attempt: its status code (0 when no response arrived)
        /// and the response the transport built from it.
        /// </summary>
        public readonly struct Attempt
        {
            /// <summary>HTTP status code, or 0 when no response arrived (timeout, no connection).</summary>
            public long StatusCode { get; }

            /// <summary>The response built from this attempt.</summary>
            public NPCResponse Response { get; }

            /// <summary>
            /// The delay the server asked for (Retry-After header, or the body's
            /// <c>retryAfter</c>), or null when it sent none. Unlike
            /// <see cref="NPCResponse.retryAfter"/> this tells "Retry-After: 0"
            /// (retry now) apart from no Retry-After at all.
            /// </summary>
            public int? RetryAfterSeconds { get; }

            /// <summary>Creates an attempt result.</summary>
            public Attempt(long statusCode, NPCResponse response)
                : this(statusCode, response, null)
            {
            }

            /// <summary>Creates an attempt result with the delay the server asked for.</summary>
            public Attempt(long statusCode, NPCResponse response, int? retryAfterSeconds)
            {
                StatusCode = statusCode;
                Response = response;
                RetryAfterSeconds = retryAfterSeconds;
            }
        }

        /// <summary>
        /// Parses a Retry-After header value: either delay-seconds or an HTTP-date.
        /// </summary>
        /// <param name="value">The header value</param>
        /// <param name="now">The current time, used for an HTTP-date</param>
        /// <param name="seconds">Seconds to wait (0 for a date in the past)</param>
        /// <returns>True if the value is valid</returns>
        public static bool TryParseRetryAfter(string value, DateTimeOffset now, out int seconds)
        {
            seconds = 0;
            if (string.IsNullOrWhiteSpace(value))
                return false;

            string trimmed = value.Trim();

            if (IsAllDigits(trimmed))
            {
                seconds = long.TryParse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out long delay)
                    && delay <= int.MaxValue
                    ? (int)delay
                    : int.MaxValue;
                return true;
            }

            if (DateTimeOffset.TryParseExact(trimmed, HttpDateFormats, CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AllowWhiteSpaces, out DateTimeOffset date))
            {
                double until = Math.Ceiling((date - now).TotalSeconds);
                seconds = until <= 0 ? 0 : until >= int.MaxValue ? int.MaxValue : (int)until;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Seconds the server asked the client to wait: the Retry-After header when valid,
        /// otherwise the JSON body's <c>retryAfter</c> (a custom backend may forward
        /// only the body), otherwise 0.
        /// </summary>
        public static int ReadRetryAfter(string header, int bodyRetryAfter, DateTimeOffset now)
        {
            return TryReadRetryAfter(header, bodyRetryAfter, now, out int seconds) ? seconds : 0;
        }

        /// <summary>
        /// Like <see cref="ReadRetryAfter"/>, but reports whether the server asked for a
        /// delay at all: true for a valid Retry-After header (including 0) or a positive
        /// body <c>retryAfter</c>.
        /// </summary>
        public static bool TryReadRetryAfter(string header, int bodyRetryAfter, DateTimeOffset now, out int seconds)
        {
            if (TryParseRetryAfter(header, now, out seconds))
                return true;
            if (bodyRetryAfter > 0)
            {
                seconds = bodyRetryAfter;
                return true;
            }
            seconds = 0;
            return false;
        }

        /// <summary>
        /// Builds the SDK's error response for an HTTP 503 from LoreMind:
        /// <see cref="LoreMindErrorCodes.LoreUnavailable"/> when the NPC's lore is
        /// unavailable, otherwise <see cref="LoreMindErrorCodes.ServiceUnavailable"/>.
        /// </summary>
        /// <param name="body">The parsed JSON body, or null</param>
        /// <param name="retryAfterSeconds">Seconds the server asked the client to wait</param>
        public static NPCResponse MapServiceUnavailable(NPCResponse body, int retryAfterSeconds)
        {
            bool loreUnavailable = IsLoreUnavailable(body);

            string message = !string.IsNullOrEmpty(body?.message)
                ? body.message
                : loreUnavailable
                    ? "The NPC's lore could not be searched right now. Please try again."
                    : "The AI service is temporarily unavailable. Please try again.";

            return new NPCResponse
            {
                success = false,
                error = loreUnavailable ? LoreMindErrorCodes.LoreUnavailable : LoreMindErrorCodes.ServiceUnavailable,
                message = message,
                retryAfter = retryAfterSeconds
            };
        }

        /// <summary>
        /// Sends a request, retrying a 503 that carries Retry-After after the delay the
        /// server asked for, up to <see cref="MaxAttempts"/> attempts. Returns the first
        /// response that is not retried, or the last one.
        ///
        /// Only that 503 is retried. Timeouts and dropped connections are returned
        /// as errors.
        /// </summary>
        /// <param name="sendOnce">Sends one attempt</param>
        /// <param name="waitSeconds">Waits the given number of seconds</param>
        public static Task<NPCResponse> SendWithRetryAsync(
            Func<Task<Attempt>> sendOnce, Func<int, Task> waitSeconds)
        {
            return SendWithRetryAsync(sendOnce, waitSeconds, CancellationToken.None);
        }

        /// <summary>
        /// <see cref="SendWithRetryAsync(Func{Task{Attempt}}, Func{int, Task})"/> that stops
        /// once <paramref name="cancellationToken"/> is cancelled: no further attempt is
        /// sent and a <see cref="LoreMindErrorCodes.Cancelled"/> response is returned.
        /// </summary>
        public static Task<NPCResponse> SendWithRetryAsync(
            Func<Task<Attempt>> sendOnce, Func<int, Task> waitSeconds, CancellationToken cancellationToken)
        {
            if (sendOnce == null)
                throw new ArgumentNullException(nameof(sendOnce));
            if (waitSeconds == null)
                throw new ArgumentNullException(nameof(waitSeconds));

            return SendWithRetryCoreAsync(sendOnce, waitSeconds, cancellationToken);
        }

        /// <summary>
        /// Waits the given number of seconds without blocking the main thread.
        /// Yields once per frame, like the SDK's request loops, so it also works
        /// on platforms without threads (WebGL).
        /// </summary>
        public static Task WaitSecondsAsync(int seconds)
        {
            return WaitSecondsAsync(seconds, CancellationToken.None);
        }

        /// <summary>
        /// <see cref="WaitSecondsAsync(int)"/> that returns early once
        /// <paramref name="cancellationToken"/> is cancelled.
        /// </summary>
        public static Task WaitSecondsAsync(int seconds, CancellationToken cancellationToken)
        {
            if (seconds <= 0 || cancellationToken.IsCancellationRequested)
                return Task.CompletedTask;
            return WaitCoreAsync(seconds, cancellationToken);
        }

        /// <summary>The response the SDK returns for a cancelled request (never dialogue).</summary>
        public static NPCResponse CancelledResponse()
        {
            return new NPCResponse
            {
                success = false,
                error = LoreMindErrorCodes.Cancelled,
                message = "The request was cancelled."
            };
        }

        private static async Task<NPCResponse> SendWithRetryCoreAsync(
            Func<Task<Attempt>> sendOnce, Func<int, Task> waitSeconds, CancellationToken cancellationToken)
        {
            for (int attempt = 1; ; attempt++)
            {
                if (cancellationToken.IsCancellationRequested)
                    return CancelledResponse();

                Attempt result = await sendOnce();

                if (!ShouldRetry(result, attempt, out int delay))
                    return result.Response;

                LoreMindLogger.LogWarning(LogCategory.Lore,
                    $"[LoreMind] {result.Response.error}: retrying in {delay}s as the server asked " +
                    $"(attempt {attempt + 1} of {MaxAttempts})");

                await waitSeconds(delay);
            }
        }

        private static bool ShouldRetry(Attempt result, int attempt, out int delay)
        {
            delay = 0;
            if (attempt >= MaxAttempts || result.Response == null)
                return false;
            if (result.StatusCode != ServiceUnavailableStatus)
                return false;

            // "Retry-After: 0" means retry now; no
            // Retry-After at all means the server did not ask for a retry.
            if (result.RetryAfterSeconds.HasValue)
            {
                delay = result.RetryAfterSeconds.Value;
                return delay >= 0 && delay <= MaxRetryAfterSeconds;
            }

            delay = result.Response.retryAfter;
            return delay > 0 && delay <= MaxRetryAfterSeconds;
        }

        private static async Task WaitCoreAsync(int seconds, CancellationToken cancellationToken)
        {
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            long waitMs = seconds * 1000L;
            while (stopwatch.ElapsedMilliseconds < waitMs && !cancellationToken.IsCancellationRequested)
            {
                await Task.Yield();
            }
        }

        private static bool IsLoreUnavailable(NPCResponse body)
        {
            return body != null
                && (string.Equals(body.error, LoreUnavailableServerError, StringComparison.OrdinalIgnoreCase)
                    || body.error == LoreMindErrorCodes.LoreUnavailable);
        }

        private static bool IsAllDigits(string value)
        {
            foreach (char c in value)
            {
                if (c < '0' || c > '9')
                    return false;
            }
            return value.Length > 0;
        }
    }
}
