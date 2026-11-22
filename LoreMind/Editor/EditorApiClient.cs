#if UNITY_EDITOR
using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using Peek.LoreMind.Cloud;
using Peek.LoreMind.Cloud.Data;

namespace Peek.LoreMind.Editor
{
    /// <summary>
    /// API client for Editor-only operations using Editor API keys (sk_editor_*).
    /// This client is NOT included in builds - it's Editor-only.
    ///
    /// Use this client for fetching Entity Minds and other Editor operations.
    /// Runtime gameplay uses LoreMindNPC with a transport (see Documentation.md).
    /// Every call accepts an optional CancellationToken; a cancelled call aborts its
    /// request and throws OperationCanceledException.
    /// </summary>
    public class EditorApiClient
    {
        private readonly string _baseUrl;
        private readonly string _editorApiKey;

        /// <summary>
        /// Creates a new Editor API client.
        /// </summary>
        /// <param name="baseUrl">The LoreMind API base URL</param>
        /// <param name="editorApiKey">The Editor API key (sk_editor_*)</param>
        /// <exception cref="ArgumentNullException">Thrown when baseUrl or editorApiKey is null</exception>
        /// <exception cref="ArgumentException">
        /// Thrown when baseUrl or editorApiKey is empty or whitespace, or baseUrl is not
        /// allowed by the URL policy (https, or http only to localhost). The Editor API
        /// key is sent to this URL, so the check is here, where no caller can skip it.
        /// Editor tools create clients through LoreMindEditorClients, which uses the
        /// validated LoreMindProjectSettings.GetBaseUrl().
        /// </exception>
        public EditorApiClient(string baseUrl, string editorApiKey)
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

        /// <summary>
        /// Gets the Authorization header value for API requests.
        /// </summary>
        /// <returns>Bearer token string</returns>
        public string GetAuthorizationHeader()
        {
            return $"Bearer {_editorApiKey}";
        }

        /// <summary>
        /// Applies the auth header, API version and timeout every LoreMind call uses.
        /// The timeout covers a slow first reply (see LoreMindRequestPolicy).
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
        /// Sends <paramref name="request"/> with the API settings, and returns the parsed
        /// JSON body. Throws with the server's own message on an HTTP error, and
        /// OperationCanceledException when <paramref name="cancellationToken"/> fires.
        /// </summary>
        private async Task<T> SendAsync<T>(UnityWebRequest request, CancellationToken cancellationToken) where T : class
        {
            ApplyApiSettings(request);

            // Editor data (document exports) can be large, so no response-size cap here
            var outcome = await LoreMindHttp.SendAsync(request, 0, cancellationToken);
            if (outcome == LoreMindHttp.Outcome.Cancelled)
                throw new OperationCanceledException(cancellationToken);

            if (request.result != UnityWebRequest.Result.Success)
            {
                throw new Exception(DescribeHttpError(request.responseCode, request.downloadHandler?.text, request.error));
            }

            return JsonUtility.FromJson<T>(request.downloadHandler.text);
        }

        /// <summary>
        /// Builds the URL for the Entity Minds endpoint.
        /// </summary>
        /// <returns>Full URL for the minds endpoint</returns>
        public string BuildMindsUrl()
        {
            return $"{_baseUrl}/lore/minds";
        }

        /// <summary>
        /// Fetches all Entity Minds for the project associated with this API key.
        /// </summary>
        /// <returns>Array of EntityMindInfo objects</returns>
        /// <exception cref="Exception">Thrown when the request fails or returns an error</exception>
        public async Task<EntityMindInfo[]> FetchEntityMindsAsync(CancellationToken cancellationToken = default)
        {
            string url = BuildMindsUrl();

            using (var request = UnityWebRequest.Get(url))
            {
                var response = await SendAsync<EntityMindsResponse>(request, cancellationToken);

                if (!string.IsNullOrEmpty(response?.error))
                {
                    throw new Exception(response.error);
                }

                return response?.minds ?? Array.Empty<EntityMindInfo>();
            }
        }

        #region Lore Tags API

        /// <summary>
        /// Builds the URL for the Lore Tags endpoint.
        /// </summary>
        public string BuildTagsUrl()
        {
            return $"{_baseUrl}/lore/tags";
        }

        /// <summary>
        /// Fetches all lore tags for the project associated with this API key.
        /// </summary>
        /// <returns>Array of LoreTagInfo objects</returns>
        /// <exception cref="Exception">Thrown when the request fails or returns an error</exception>
        public async Task<LoreTagInfo[]> FetchTagsAsync(CancellationToken cancellationToken = default)
        {
            string url = BuildTagsUrl();

            using (var request = UnityWebRequest.Get(url))
            {
                var response = await SendAsync<LoreTagsResponse>(request, cancellationToken);

                if (!string.IsNullOrEmpty(response?.error))
                {
                    throw new Exception(response.error);
                }

                return response?.tags ?? Array.Empty<LoreTagInfo>();
            }
        }

        #endregion

        #region Test Players API

        /// <summary>
        /// Builds the URL for the Test Players endpoint.
        /// </summary>
        public string BuildTestPlayersUrl()
        {
            return $"{_baseUrl}/lore/test-players";
        }

        /// <summary>
        /// Builds the URL for a specific test player.
        /// </summary>
        public string BuildTestPlayerUrl(string testPlayerId)
        {
            return $"{_baseUrl}/lore/test-players/{Uri.EscapeDataString(testPlayerId ?? "")}";
        }

        /// <summary>
        /// Builds the URL for test player memories.
        /// </summary>
        public string BuildTestPlayerMemoriesUrl(string testPlayerId, string mindId = null)
        {
            string url = $"{_baseUrl}/lore/test-players/{Uri.EscapeDataString(testPlayerId ?? "")}/memories";
            if (!string.IsNullOrEmpty(mindId))
            {
                url += $"?mindId={UnityWebRequest.EscapeURL(mindId)}";
            }
            return url;
        }

        /// <summary>
        /// Fetches all test players for the project.
        /// </summary>
        public async Task<TestPlayerInfo[]> FetchTestPlayersAsync(CancellationToken cancellationToken = default)
        {
            string url = BuildTestPlayersUrl();

            using (var request = UnityWebRequest.Get(url))
            {
                var response = await SendAsync<TestPlayersResponse>(request, cancellationToken);

                if (!string.IsNullOrEmpty(response?.error))
                {
                    throw new Exception(response.error);
                }

                return response?.testPlayers ?? Array.Empty<TestPlayerInfo>();
            }
        }

        /// <summary>
        /// Gets a specific test player by ID.
        /// </summary>
        public async Task<TestPlayerInfo> GetTestPlayerAsync(string testPlayerId, CancellationToken cancellationToken = default)
        {
            string url = BuildTestPlayerUrl(testPlayerId);

            using (var request = UnityWebRequest.Get(url))
            {
                var response = await SendAsync<TestPlayerResponse>(request, cancellationToken);

                if (!string.IsNullOrEmpty(response?.error))
                {
                    throw new Exception(response.error);
                }

                return response?.testPlayer;
            }
        }

        /// <summary>
        /// Fetches memories for a test player, optionally filtered by mind ID.
        /// </summary>
        public async Task<MemoryInfo[]> FetchTestPlayerMemoriesAsync(string testPlayerId, string mindId = null, CancellationToken cancellationToken = default)
        {
            string url = BuildTestPlayerMemoriesUrl(testPlayerId, mindId);

            using (var request = UnityWebRequest.Get(url))
            {
                var response = await SendAsync<MemoriesResponse>(request, cancellationToken);

                if (!string.IsNullOrEmpty(response?.error))
                {
                    throw new Exception(response.error);
                }

                return response?.memories ?? Array.Empty<MemoryInfo>();
            }
        }

        /// <summary>
        /// Clears memories for a test player, optionally filtered by mind ID.
        /// </summary>
        public async Task<int> ClearTestPlayerMemoriesAsync(string testPlayerId, string mindId = null, CancellationToken cancellationToken = default)
        {
            string url = BuildTestPlayerMemoriesUrl(testPlayerId, mindId);

            using (var request = UnityWebRequest.Delete(url))
            {
                request.downloadHandler = new DownloadHandlerBuffer();
                var response = await SendAsync<ClearMemoriesResponse>(request, cancellationToken);

                if (!string.IsNullOrEmpty(response?.error))
                {
                    throw new Exception(response.error);
                }

                return response?.deletedCount ?? 0;
            }
        }

        #endregion

        #region Lore Documents API

        /// <summary>
        /// Builds the URL for the Lore Documents list endpoint.
        /// </summary>
        public string BuildDocumentsUrl(int limit = 50, int offset = 0, string status = null)
        {
            string url = $"{_baseUrl}/lore/documents?limit={limit}&offset={offset}";
            if (!string.IsNullOrEmpty(status))
            {
                url += $"&status={UnityWebRequest.EscapeURL(status)}";
            }
            return url;
        }

        /// <summary>
        /// Builds the URL for a specific document.
        /// </summary>
        public string BuildDocumentUrl(string documentId)
        {
            return $"{_baseUrl}/lore/documents/{Uri.EscapeDataString(documentId ?? "")}";
        }

        /// <summary>
        /// Builds the URL for the Documents export endpoint (full content + chunks).
        /// </summary>
        public string BuildDocumentsExportUrl(int limit = 20, int offset = 0)
        {
            return $"{_baseUrl}/lore/documents/export?limit={limit}&offset={offset}";
        }

        /// <summary>
        /// Exports documents with full content, chunks, and tags in a single paginated request.
        /// More efficient than fetching each document individually.
        /// </summary>
        public async Task<LoreDocumentsResponse> ExportDocumentsAsync(int limit = 20, int offset = 0, CancellationToken cancellationToken = default)
        {
            string url = BuildDocumentsExportUrl(limit, offset);

            using (var request = UnityWebRequest.Get(url))
            {
                var response = await SendAsync<LoreDocumentsResponse>(request, cancellationToken);

                if (!string.IsNullOrEmpty(response?.error))
                {
                    throw new Exception(response.error);
                }

                return response;
            }
        }

        /// <summary>
        /// Fetches a paginated list of documents for the project.
        /// </summary>
        public async Task<LoreDocumentsResponse> FetchDocumentsAsync(int limit = 50, int offset = 0, string status = null, CancellationToken cancellationToken = default)
        {
            string url = BuildDocumentsUrl(limit, offset, status);

            using (var request = UnityWebRequest.Get(url))
            {
                var response = await SendAsync<LoreDocumentsResponse>(request, cancellationToken);

                if (!string.IsNullOrEmpty(response?.error))
                {
                    throw new Exception(response.error);
                }

                return response;
            }
        }

        /// <summary>
        /// Fetches a single document with full content and chunks.
        /// </summary>
        public async Task<LoreDocumentInfo> GetDocumentAsync(string documentId, CancellationToken cancellationToken = default)
        {
            string url = BuildDocumentUrl(documentId);

            using (var request = UnityWebRequest.Get(url))
            {
                var response = await SendAsync<LoreDocumentResponse>(request, cancellationToken);

                if (!string.IsNullOrEmpty(response?.error))
                {
                    throw new Exception(response.error);
                }

                return response?.document;
            }
        }

        #endregion

        #region Locations API

        /// <summary>
        /// Builds the URL for the Locations endpoint.
        /// </summary>
        public string BuildLocationsUrl()
        {
            return $"{_baseUrl}/lore/locations";
        }

        /// <summary>
        /// Fetches all locations for the project.
        /// </summary>
        public async Task<LoreLocationInfo[]> FetchLocationsAsync(CancellationToken cancellationToken = default)
        {
            string url = BuildLocationsUrl();

            using (var request = UnityWebRequest.Get(url))
            {
                var response = await SendAsync<LocationsResponse>(request, cancellationToken);

                if (!string.IsNullOrEmpty(response?.error))
                {
                    throw new Exception(response.error);
                }

                return response?.locations ?? Array.Empty<LoreLocationInfo>();
            }
        }

        #endregion

        #region Relationships API

        /// <summary>
        /// Builds the URL for the Relationships endpoint.
        /// </summary>
        public string BuildRelationshipsUrl(string entityMindId = null)
        {
            string url = $"{_baseUrl}/lore/relationships";
            if (!string.IsNullOrEmpty(entityMindId))
            {
                url += $"?entityMindId={UnityWebRequest.EscapeURL(entityMindId)}";
            }
            return url;
        }

        /// <summary>
        /// Fetches all relationships for the project, optionally filtered by entity mind.
        /// </summary>
        public async Task<RelationshipInfo[]> FetchRelationshipsAsync(string entityMindId = null, CancellationToken cancellationToken = default)
        {
            string url = BuildRelationshipsUrl(entityMindId);

            using (var request = UnityWebRequest.Get(url))
            {
                var response = await SendAsync<RelationshipsResponse>(request, cancellationToken);

                if (!string.IsNullOrEmpty(response?.error))
                {
                    throw new Exception(response.error);
                }

                return response?.relationships ?? Array.Empty<RelationshipInfo>();
            }
        }

        #endregion

        #region Relationship Types API

        /// <summary>
        /// Builds the URL for the Custom Relationship Types endpoint.
        /// </summary>
        public string BuildRelationshipTypesUrl()
        {
            return $"{_baseUrl}/lore/relationship-types";
        }

        /// <summary>
        /// Fetches all custom relationship types for the project.
        /// </summary>
        public async Task<CustomRelationshipTypeInfo[]> FetchRelationshipTypesAsync(CancellationToken cancellationToken = default)
        {
            string url = BuildRelationshipTypesUrl();

            using (var request = UnityWebRequest.Get(url))
            {
                var response = await SendAsync<CustomRelationshipTypesResponse>(request, cancellationToken);

                if (!string.IsNullOrEmpty(response?.error))
                {
                    throw new Exception(response.error);
                }

                return response?.customTypes ?? Array.Empty<CustomRelationshipTypeInfo>();
            }
        }

        #endregion

        #region Project Settings API

        /// <summary>
        /// Builds the URL for the Project Settings endpoint.
        /// </summary>
        public string BuildProjectSettingsUrl()
        {
            return $"{_baseUrl}/lore/project-settings";
        }

        /// <summary>
        /// Fetches project-level intelligence settings.
        /// </summary>
        public async Task<ProjectSettingsInfo> FetchProjectSettingsAsync(CancellationToken cancellationToken = default)
        {
            string url = BuildProjectSettingsUrl();

            using (var request = UnityWebRequest.Get(url))
            {
                var response = await SendAsync<ProjectSettingsResponse>(request, cancellationToken);

                if (!string.IsNullOrEmpty(response?.error))
                {
                    throw new Exception(response.error);
                }

                return response?.settings;
            }
        }

        #endregion

        #region Error Handling

        /// <summary>
        /// Turns a failed Editor API call into a readable message, keeping the server's
        /// own explanation (for example the Terms of Service notice on a 403).
        /// </summary>
        internal static string DescribeHttpError(long responseCode, string body, string transportError)
        {
            string serverMessage = LoreMindHttpErrors.ServerMessage(body);

            switch (responseCode)
            {
                case 401:
                    return "Invalid Editor API Key. Please verify your key in the LoreMind dashboard." +
                           (serverMessage != null ? $" ({serverMessage})" : "");
                case 403:
                    if (string.Equals(LoreMindHttpErrors.ServerCode(body), LoreMindErrorCodes.TermsNotAccepted, StringComparison.Ordinal))
                        return serverMessage ?? "The updated Terms of Service must be accepted in the LoreMind dashboard.";
                    return serverMessage ?? "Access denied. This API key may not have permission to access this project.";
                case 404:
                    return serverMessage ?? "Resource not found. Please verify the ID is correct.";
                case 409:
                    return serverMessage ?? "Conflict: A test player with this playerId already exists.";
                default:
                    string detail = serverMessage ?? transportError ?? "No response from the server";
                    return responseCode > 0 ? $"Request failed: {detail} (HTTP {responseCode})" : $"Request failed: {detail}";
            }
        }

        #endregion
    }
}
#endif
