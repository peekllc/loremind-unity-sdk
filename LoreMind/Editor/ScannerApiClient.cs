#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using Peek.LoreMind.Cloud;
using Peek.LoreMind.Cloud.Data;
using Peek.LoreMind.Editor.Scanner;

namespace Peek.LoreMind.Editor
{
    /// <summary>
    /// API client for Scanner operations using Editor API keys (sk_editor_*).
    /// Handles file upload, job polling, cost estimation, and rescan.
    /// Editor-only — not included in builds.
    /// </summary>
    public class ScannerApiClient
    {
        private readonly string _baseUrl;
        private readonly string _editorApiKey;

        /// <summary>
        /// Creates a Scanner client. Throws <see cref="ArgumentException"/> when the base
        /// URL is not allowed by the URL policy (https, or http only to localhost): the
        /// Editor API key is sent to it. Editor tools use LoreMindEditorClients.
        /// </summary>
        public ScannerApiClient(string baseUrl, string editorApiKey)
        {
            if (baseUrl == null)
                throw new ArgumentNullException(nameof(baseUrl));
            if (string.IsNullOrWhiteSpace(baseUrl))
                throw new ArgumentException("Base URL cannot be empty or whitespace", nameof(baseUrl));
            string urlProblem = LoreMindUrlPolicy.Validate(baseUrl, allowLoopbackHttp: true);
            if (urlProblem != null)
                throw new ArgumentException($"Base URL is not allowed: {urlProblem}", nameof(baseUrl));
            if (editorApiKey == null)
                throw new ArgumentNullException(nameof(editorApiKey));
            if (string.IsNullOrWhiteSpace(editorApiKey))
                throw new ArgumentException("Editor API key cannot be empty or whitespace", nameof(editorApiKey));

            _baseUrl = baseUrl.Trim().TrimEnd('/');
            _editorApiKey = editorApiKey.Trim();
        }

        #region URL Builders

        public string GetAuthorizationHeader()
        {
            return $"Bearer {_editorApiKey}";
        }

        /// <summary>
        /// Applies the auth header, API version and timeout every LoreMind call uses.
        /// The timeout covers a slow first reply (see LoreMindRequestPolicy).
        /// Not for the signed-URL archive upload, which goes to storage, not LoreMind.
        /// </summary>
        internal void ApplyApiSettings(UnityWebRequest request)
        {
            request.SetRequestHeader("Authorization", GetAuthorizationHeader());
            request.SetRequestHeader("X-API-Version", "1");
            request.timeout = LoreMindRequestPolicy.RequestTimeoutSeconds;
            // Never replay the Editor key to another host on a redirect
            LoreMindHttp.ApplySecurityDefaults(request);
        }

        /// <summary>
        /// Sends a LoreMind API request and parses the JSON body. Throws with a readable
        /// message on an HTTP error, OperationCanceledException when cancelled.
        /// </summary>
        private async Task<T> SendAsync<T>(UnityWebRequest request, CancellationToken cancellationToken) where T : class
        {
            ApplyApiSettings(request);

            var outcome = await LoreMindHttp.SendAsync(request, 0, cancellationToken);
            if (outcome == LoreMindHttp.Outcome.Cancelled)
                throw new OperationCanceledException(cancellationToken);

            if (request.result != UnityWebRequest.Result.Success)
            {
                throw new Exception(DescribeHttpError(request.responseCode, request.downloadHandler?.text, request.error));
            }

            return JsonUtility.FromJson<T>(request.downloadHandler.text);
        }

        private static UnityWebRequest CreateJsonPost(string url, string json)
        {
            var request = new UnityWebRequest(url, "POST");
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            return request;
        }

        public string BuildEstimateUrl()
        {
            return $"{_baseUrl}/scanner/estimate";
        }

        public string BuildJobsUrl()
        {
            return $"{_baseUrl}/scanner/jobs";
        }

        public string BuildJobUrl(string jobId)
        {
            return $"{_baseUrl}/scanner/jobs/{Uri.EscapeDataString(jobId ?? "")}";
        }

        public string BuildCommitUrl()
        {
            return $"{_baseUrl}/scanner/commit";
        }

        public string BuildRescanUrl()
        {
            return $"{_baseUrl}/scanner/rescan";
        }

        public string BuildSubmitArchiveUrl()
        {
            return $"{_baseUrl}/scanner/submit-archive";
        }

        public string BuildConfirmArchiveUrl()
        {
            return $"{_baseUrl}/scanner/submit-archive/confirm";
        }

        #endregion

        #region API Methods

        /// <summary>
        /// Estimates the credit cost for scanning the given files.
        /// </summary>
        public async Task<ScanEstimateResponse> EstimateAsync(ScanEstimateFileInfo[] files, CancellationToken cancellationToken = default)
        {
            string url = BuildEstimateUrl();
            string json = BuildEstimateJson(files);

            using (var request = CreateJsonPost(url, json))
            {
                return await SendAsync<ScanEstimateResponse>(request, cancellationToken);
            }
        }

        /// <summary>
        /// Gets the status of a specific scan job.
        /// </summary>
        public async Task<ScanJobStatusResponse> GetJobStatusAsync(string jobId, CancellationToken cancellationToken = default)
        {
            string url = BuildJobUrl(jobId);

            using (var request = UnityWebRequest.Get(url))
            {
                return await SendAsync<ScanJobStatusResponse>(request, cancellationToken);
            }
        }

        /// <summary>
        /// Lists all scan jobs for this project.
        /// </summary>
        public async Task<ScanJobListResponse> ListJobsAsync(CancellationToken cancellationToken = default)
        {
            string url = BuildJobsUrl();

            using (var request = UnityWebRequest.Get(url))
            {
                return await SendAsync<ScanJobListResponse>(request, cancellationToken);
            }
        }

        /// <summary>
        /// Compares local file hashes against the last scan to detect changes.
        /// </summary>
        public async Task<ScanRescanResponse> RescanAsync(ScanRescanFileHash[] fileHashes, CancellationToken cancellationToken = default)
        {
            string url = BuildRescanUrl();
            string json = BuildRescanJson(fileHashes);

            using (var request = CreateJsonPost(url, json))
            {
                return await SendAsync<ScanRescanResponse>(request, cancellationToken);
            }
        }

        /// <summary>
        /// Submits an archive manifest (JSON only, no files).
        /// Returns a signed upload URL for the archive.
        /// </summary>
        public async Task<ArchiveSubmitResponse> SubmitArchiveAsync(
            ArchiveManifestFile[] files,
            string userContext,
            string idempotencyKey,
            long totalSizeBytes,
            CancellationToken cancellationToken = default)
        {
            string url = BuildSubmitArchiveUrl();
            string json = BuildArchiveManifestJson(files, userContext, idempotencyKey, totalSizeBytes);

            using (var request = CreateJsonPost(url, json))
            {
                return await SendAsync<ArchiveSubmitResponse>(request, cancellationToken);
            }
        }

        /// <summary>
        /// Uploads a ZIP file to the signed upload URL.
        /// Reports progress via onProgress callback (0.0 to 1.0).
        /// The file is streamed from disk (not loaded into memory), and only an https
        /// signed upload URL is accepted.
        /// </summary>
        public async Task UploadArchiveAsync(string signedUrl, string zipFilePath, Action<float> onProgress = null,
            CancellationToken cancellationToken = default)
        {
            string problem = ValidateUploadUrl(signedUrl);
            if (problem != null)
                throw new Exception($"Archive upload refused: {problem}");

            using (var request = new UnityWebRequest(signedUrl, "PUT"))
            {
                // https://docs.unity3d.com/ScriptReference/Networking.UploadHandlerFile.html
                request.uploadHandler = new UploadHandlerFile(zipFilePath);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/zip");
                // No Authorization header: the signed URL provides access
                request.timeout = 600; // 10 minutes for large uploads
                request.redirectLimit = 0;

                var operation = request.SendWebRequest();
                while (!operation.isDone)
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        request.Abort();
                        throw new OperationCanceledException(cancellationToken);
                    }
                    onProgress?.Invoke(request.uploadProgress);
                    await Task.Yield();
                }

                // Report completion
                onProgress?.Invoke(1.0f);

                if (request.result != UnityWebRequest.Result.Success)
                {
                    throw new Exception($"Archive upload failed (HTTP {request.responseCode}): {request.error}");
                }
            }
        }

        /// <summary>
        /// Checks the signed upload URL returned by LoreMind: https, no credentials,
        /// and the expected upload host.
        /// </summary>
        /// <returns>Null when the URL is acceptable, otherwise the reason</returns>
        internal static string ValidateUploadUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out Uri uri))
                return "the upload URL is not a valid absolute URL.";
            if (uri.Scheme != Uri.UriSchemeHttps)
                return "the upload URL must use https.";
            if (!string.IsNullOrEmpty(uri.UserInfo))
                return "the upload URL must not contain credentials.";

            string host = uri.Host.ToLowerInvariant();
            if (host != "storage.googleapis.com" && !host.EndsWith(".storage.googleapis.com", StringComparison.Ordinal))
                return $"unexpected upload host '{uri.Host}'.";

            return null;
        }

        /// <summary>
        /// Confirms that the archive has been uploaded, transitioning the job to QUEUED.
        /// </summary>
        public async Task<ArchiveConfirmResponse> ConfirmArchiveAsync(string jobId, CancellationToken cancellationToken = default)
        {
            string url = BuildConfirmArchiveUrl();
            string json = $"{{\"jobId\":\"{LoreMindJson.Escape(jobId)}\"}}";

            using (var request = CreateJsonPost(url, json))
            {
                return await SendAsync<ArchiveConfirmResponse>(request, cancellationToken);
            }
        }

        #endregion

        #region JSON Building

        internal string BuildEstimateJson(ScanEstimateFileInfo[] files)
        {
            var sb = new StringBuilder();
            sb.Append("{\"files\":[");
            for (int i = 0; i < files.Length; i++)
            {
                if (i > 0) sb.Append(",");
                sb.Append("{");
                sb.Append($"\"filename\":\"{LoreMindJson.Escape(files[i].filename)}\"");
                sb.Append($",\"sizeBytes\":{files[i].sizeBytes}");
                sb.Append("}");
            }
            sb.Append("]}");
            return sb.ToString();
        }

        internal string BuildRescanJson(ScanRescanFileHash[] fileHashes)
        {
            var sb = new StringBuilder();
            sb.Append("{\"files\":[");
            for (int i = 0; i < fileHashes.Length; i++)
            {
                if (i > 0) sb.Append(",");
                sb.Append("{");
                sb.Append($"\"filename\":\"{LoreMindJson.Escape(fileHashes[i].filename)}\"");
                sb.Append($",\"contentHash\":\"{LoreMindJson.Escape(fileHashes[i].contentHash)}\"");
                sb.Append("}");
            }
            sb.Append("]}");
            return sb.ToString();
        }

        internal string BuildArchiveManifestJson(
            ArchiveManifestFile[] files,
            string userContext,
            string idempotencyKey,
            long totalSizeBytes)
        {
            var sb = new StringBuilder();
            sb.Append("{\"files\":[");
            for (int i = 0; i < files.Length; i++)
            {
                if (i > 0) sb.Append(",");
                sb.Append("{");
                sb.Append($"\"filename\":\"{LoreMindJson.Escape(files[i].filename)}\"");
                sb.Append($",\"relativePath\":\"{LoreMindJson.Escape(files[i].relativePath)}\"");
                sb.Append($",\"sizeBytes\":{files[i].sizeBytes}");
                sb.Append($",\"contentHash\":\"{LoreMindJson.Escape(files[i].contentHash)}\"");
                sb.Append("}");
            }
            sb.Append("]");
            sb.Append($",\"totalSizeBytes\":{totalSizeBytes}");

            if (!string.IsNullOrEmpty(userContext))
                sb.Append($",\"userContext\":\"{LoreMindJson.Escape(userContext)}\"");

            if (!string.IsNullOrEmpty(idempotencyKey))
                sb.Append($",\"idempotencyKey\":\"{LoreMindJson.Escape(idempotencyKey)}\"");

            sb.Append("}");
            return sb.ToString();
        }

        #endregion

        #region Error Handling

        /// <summary>
        /// Turns a failed Scanner API call into a readable message, keeping the
        /// server's own explanation where it gives one.
        /// </summary>
        internal static string DescribeHttpError(long responseCode, string responseBody, string transportError)
        {
            string detail = LoreMindHttpErrors.ServerMessage(responseBody);

            switch (responseCode)
            {
                case 400:
                    return !string.IsNullOrEmpty(detail)
                        ? $"The server rejected the request: {detail}"
                        : "The server rejected the request. This may be caused by unsupported file types, " +
                          "files that are too large, or too many files. Try selecting fewer files.";
                case 401:
                    return "Invalid Editor API Key. Verify your key in LoreMind Control Panel.";
                case 402:
                    return "Insufficient credits. Purchase more in the LoreMind dashboard.";
                case 403:
                    return detail ?? "Access denied. This API key may not have permission to use the Scanner for this project.";
                case 404:
                    return detail ?? "Project not found or access denied.";
                case 413:
                    return "Upload too large. Try selecting fewer or smaller files.";
                case 429:
                    return "Rate limited. Please wait a moment and try again.";
                default:
                    return !string.IsNullOrEmpty(detail)
                        ? $"Request failed (HTTP {responseCode}): {detail}"
                        : $"Request failed (HTTP {responseCode}): {transportError}";
            }
        }

        #endregion
    }
}
#endif
