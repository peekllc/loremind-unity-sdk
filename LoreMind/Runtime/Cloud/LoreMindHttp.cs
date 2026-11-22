using System.Threading;
using System.Threading.Tasks;
using UnityEngine.Networking;

namespace Peek.LoreMind.Cloud
{
    /// <summary>
    /// Sends a UnityWebRequest and waits for it on the main thread, with
    /// cancellation and a response-size cap. Shared by every built-in transport.
    /// </summary>
    internal static class LoreMindHttp
    {
        /// <summary>How a send ended.</summary>
        internal enum Outcome
        {
            /// <summary>The request finished (successfully or with an HTTP/network error).</summary>
            Completed,
            /// <summary>The cancellation token fired; the request was aborted.</summary>
            Cancelled,
            /// <summary>The response grew past the size cap; the request was aborted.</summary>
            TooLarge
        }

        /// <summary>
        /// Sends <paramref name="request"/> and yields once per frame until it is done.
        /// Calls <see cref="UnityWebRequest.Abort"/> when <paramref name="cancellationToken"/>
        /// is cancelled, or when the response is larger than <paramref name="maxResponseBytes"/>:
        /// first by its declared Content-Length (as soon as the headers arrive, before the
        /// body is downloaded), otherwise by the bytes received so far. The received-bytes
        /// check runs once per frame, so a body without Content-Length can overshoot the
        /// cap by what arrives within one frame before it is stopped.
        /// https://docs.unity3d.com/ScriptReference/Networking.UnityWebRequest.Abort.html
        /// https://docs.unity3d.com/ScriptReference/Networking.UnityWebRequest-downloadedBytes.html
        /// https://docs.unity3d.com/ScriptReference/Networking.UnityWebRequest.GetResponseHeader.html
        /// </summary>
        public static async Task<Outcome> SendAsync(UnityWebRequest request, long maxResponseBytes, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
                return Outcome.Cancelled;

            var operation = request.SendWebRequest();

            while (!operation.isDone)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    request.Abort();
                    return Outcome.Cancelled;
                }

                if (IsTooLarge(request, maxResponseBytes))
                {
                    request.Abort();
                    return Outcome.TooLarge;
                }

                await Task.Yield();
            }

            return IsTooLarge(request, maxResponseBytes) ? Outcome.TooLarge : Outcome.Completed;
        }

        /// <summary>
        /// Settings every LoreMind API request shares: no redirects, so an
        /// Authorization header is never replayed to another host.
        /// https://docs.unity3d.com/ScriptReference/Networking.UnityWebRequest-redirectLimit.html
        /// </summary>
        public static void ApplySecurityDefaults(UnityWebRequest request)
        {
            request.redirectLimit = 0;
        }

        private static bool IsTooLarge(UnityWebRequest request, long maxResponseBytes)
        {
            if (maxResponseBytes <= 0)
                return false;

            if ((long)request.downloadedBytes > maxResponseBytes)
                return true;

            // Declared size: known before the body arrives
            string declared = request.GetResponseHeader("Content-Length");
            return declared != null
                && long.TryParse(declared.Trim(), System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out long length)
                && length > maxResponseBytes;
        }
    }
}
