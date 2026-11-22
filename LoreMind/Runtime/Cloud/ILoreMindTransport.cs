using System;
using System.Threading.Tasks;
using Peek.LoreMind.Cloud.Data;

namespace Peek.LoreMind.Cloud
{
    /// <summary>
    /// Defines how NPC requests are sent and responses received.
    /// Implement this interface to route LoreMind calls through your backend.
    ///
    /// Built-in implementations:
    /// - DirectApiTransport: Calls LoreMind API directly (Editor testing only)
    /// - CustomBackendTransport: Routes through your backend URL
    ///
    /// For custom backends (PlayFab, Firebase, UGS, Nakama, etc.), either:
    /// 1. Use CustomBackendTransport with your endpoint URL, or
    /// 2. Implement this interface for full control
    /// </summary>
    public interface ILoreMindTransport
    {
        /// <summary>
        /// Send an NPC interaction request and return the response.
        /// Your implementation handles auth, routing, and any custom logic.
        /// </summary>
        /// <param name="request">The NPC request to send</param>
        /// <returns>NPC response with generated text and metadata, or error response on failure</returns>
        Task<NPCResponse> SendRequestAsync(NPCRespondRequest request);

        /// <summary>
        /// Whether the transport is configured and ready to send requests.
        /// Check this before calling SendRequestAsync to provide better error messages.
        /// </summary>
        bool IsReady { get; }

        /// <summary>
        /// Fired when a request is about to be sent.
        /// Useful for logging, analytics, or request modification.
        /// </summary>
        event Action<NPCRespondRequest> OnRequestSending;

        /// <summary>
        /// Fired when a response is received (success or failure).
        /// Useful for logging, analytics, or response processing.
        /// </summary>
        event Action<NPCResponse> OnResponseReceived;

        /// <summary>
        /// Fired when sending throws an exception (a bug or an unexpected failure inside
        /// the transport). Network failures, timeouts and API errors (401, 402, 429,
        /// 503 ...) are NOT exceptions: they arrive through OnResponseReceived and the
        /// returned NPCResponse with success = false and an error code such as
        /// REQUEST_FAILED, CONNECTION_ERROR or RATE_LIMITED.
        /// </summary>
        event Action<Exception> OnTransportError;
    }
}
