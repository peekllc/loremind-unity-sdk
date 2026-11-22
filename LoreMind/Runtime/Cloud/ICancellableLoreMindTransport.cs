using System.Threading;
using System.Threading.Tasks;
using Peek.LoreMind.Cloud.Data;

namespace Peek.LoreMind.Cloud
{
    /// <summary>
    /// Optional companion to <see cref="ILoreMindTransport"/> for transports that can
    /// stop a request part-way. The built-in transports implement it.
    ///
    /// It is a separate interface so existing custom transports that implement only
    /// <see cref="ILoreMindTransport"/> keep compiling unchanged. Implement it too if
    /// your transport can abort its work, then LoreMindNPC stops your request when the
    /// NPC is destroyed or the application quits.
    /// </summary>
    public interface ICancellableLoreMindTransport : ILoreMindTransport
    {
        /// <summary>
        /// Sends an NPC request, stopping as soon as <paramref name="cancellationToken"/>
        /// is cancelled. A cancelled request returns an error response with
        /// <see cref="LoreMindErrorCodes.Cancelled"/> rather than throwing, and never
        /// carries NPC dialogue.
        /// </summary>
        Task<NPCResponse> SendRequestAsync(NPCRespondRequest request, CancellationToken cancellationToken);
    }

    /// <summary>
    /// Cancellation for any <see cref="ILoreMindTransport"/>.
    /// </summary>
    public static class LoreMindTransportExtensions
    {
        /// <summary>
        /// Sends <paramref name="request"/> with cancellation. A transport that implements
        /// <see cref="ICancellableLoreMindTransport"/> stops its work when the token is
        /// cancelled. Any other transport runs to completion, and its result is replaced
        /// by a <see cref="LoreMindErrorCodes.Cancelled"/> response if the token was
        /// cancelled in the meantime.
        /// </summary>
        public static async Task<NPCResponse> SendRequestAsync(
            this ILoreMindTransport transport, NPCRespondRequest request, CancellationToken cancellationToken)
        {
            if (transport == null)
                throw new System.ArgumentNullException(nameof(transport));

            if (cancellationToken.IsCancellationRequested)
                return LoreMindRequestPolicy.CancelledResponse();

            if (transport is ICancellableLoreMindTransport cancellable)
                return await cancellable.SendRequestAsync(request, cancellationToken);

            var response = await transport.SendRequestAsync(request);
            return cancellationToken.IsCancellationRequested
                ? LoreMindRequestPolicy.CancelledResponse()
                : response;
        }
    }
}
