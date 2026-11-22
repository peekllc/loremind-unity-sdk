using System;

namespace Peek.LoreMind.Cloud
{
    /// <summary>
    /// Which URLs the SDK sends API keys and player data to.
    /// Every URL must be absolute HTTPS; plain HTTP is allowed only for a loopback
    /// address (localhost) while testing in the Editor, never in a build.
    /// </summary>
    internal static class LoreMindUrlPolicy
    {
        /// <summary>LoreMind's production host.</summary>
        internal const string OfficialHost = "loremind.peekgames.dev";

        /// <summary>LoreMind's production API base URL.</summary>
        internal const string ProductionApiBaseUrl = "https://loremind.peekgames.dev/api/loremind/v1";

        /// <summary>LoreMind's production site (dashboard, docs links).</summary>
        internal const string ProductionSiteUrl = "https://loremind.peekgames.dev";

        /// <summary>
        /// Checks that <paramref name="url"/> is an absolute https URL with a host and
        /// no user name or password (http is accepted only for loopback when
        /// <paramref name="allowLoopbackHttp"/> is true). Returns null when allowed,
        /// otherwise the reason it is not.
        ///
        /// Backslashes, whitespace and control characters inside the URL are rejected:
        /// .NET's <see cref="Uri"/> reads <c>http://localhost\@evil.com/</c> as host
        /// "localhost", while other URL parsers (the WHATWG URL Standard, curl) may read
        /// it differently. Refusing them means every parser agrees on the host the key
        /// goes to. Surrounding whitespace (a pasted newline) is ignored.
        /// https://url.spec.whatwg.org/#url-parsing
        /// </summary>
        public static string Validate(string url, bool allowLoopbackHttp)
        {
            if (string.IsNullOrWhiteSpace(url))
                return "The URL is empty.";

            string trimmed = url.Trim();
            foreach (char c in trimmed)
            {
                if (c == '\\')
                    return "The URL must not contain a backslash.";
                if (char.IsWhiteSpace(c) || char.IsControl(c))
                    return "The URL must not contain spaces or control characters.";
            }

            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out Uri uri))
                return "The URL is not a valid absolute URL.";

            if (string.IsNullOrEmpty(uri.Host))
                return "The URL has no host.";

            if (!string.IsNullOrEmpty(uri.UserInfo))
                return "The URL must not contain a user name or password.";

            if (uri.Scheme == Uri.UriSchemeHttps)
                return null;

            if (uri.Scheme == Uri.UriSchemeHttp)
            {
                if (allowLoopbackHttp && uri.IsLoopback)
                    return null;
                return allowLoopbackHttp
                    ? "Plain http is only allowed for localhost; use https."
                    : "The URL must use https.";
            }

            return "The URL must use https.";
        }

        /// <summary>
        /// The URL as <see cref="Uri"/> parsed it (<see cref="Uri.AbsoluteUri"/>: lower-case
        /// scheme and host, default port removed), without a trailing slash. Callers send
        /// requests to this form, so the address used is exactly the one validated.
        /// Returns null for a URL that does not parse.
        /// </summary>
        public static string Canonicalize(string url)
        {
            if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out Uri uri))
                return null;
            return uri.AbsoluteUri.TrimEnd('/');
        }

        /// <summary>
        /// <paramref name="url"/> for a log line: any user name or password before the
        /// host is replaced with "***". Returns "" for null.
        /// </summary>
        public static string RedactForLog(string url)
        {
            if (string.IsNullOrEmpty(url))
                return "";

            int schemeEnd = url.IndexOf("://", StringComparison.Ordinal);
            int authorityStart = schemeEnd < 0 ? 0 : schemeEnd + 3;
            int authorityEnd = url.IndexOfAny(new[] { '/', '?', '#' }, authorityStart);
            if (authorityEnd < 0) authorityEnd = url.Length;

            int at = url.LastIndexOf('@', authorityEnd - 1, authorityEnd - authorityStart);
            if (at < 0)
                return url;
            return url.Substring(0, authorityStart) + "***" + url.Substring(at);
        }

        /// <summary>
        /// The website base (scheme, host and any path before /api/loremind/v1) for
        /// dashboard links, from an API base URL override. An empty, invalid or unsafe
        /// override gives the production site, so the Editor never opens an
        /// unvalidated address.
        /// </summary>
        public static string SiteBaseUrl(string apiBaseUrl, bool allowLoopbackHttp)
        {
            if (string.IsNullOrWhiteSpace(apiBaseUrl) || Validate(apiBaseUrl, allowLoopbackHttp) != null)
                return ProductionSiteUrl;

            string trimmed = apiBaseUrl.Trim().TrimEnd('/');
            const string apiSuffix = "/api/loremind/v1";
            if (trimmed.EndsWith(apiSuffix, StringComparison.OrdinalIgnoreCase))
                return trimmed.Substring(0, trimmed.Length - apiSuffix.Length);

            var uri = new Uri(trimmed);
            return $"{uri.Scheme}://{uri.Authority}";
        }

        /// <summary>True if <paramref name="url"/> points at a loopback address (localhost, 127.0.0.1, ::1).</summary>
        public static bool IsLoopback(string url)
        {
            return !string.IsNullOrWhiteSpace(url)
                && Uri.TryCreate(url.Trim(), UriKind.Absolute, out Uri uri)
                && uri.IsLoopback;
        }

        /// <summary>
        /// The host of <paramref name="url"/> when it is not LoreMind's own host
        /// (so the Editor can warn that keys go elsewhere); null for the official host,
        /// its subdomains, or an unparsable URL.
        /// </summary>
        public static string NonOfficialHost(string url)
        {
            if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out Uri uri))
                return null;

            string host = uri.Host.ToLowerInvariant();
            if (host == OfficialHost || host.EndsWith("." + OfficialHost, StringComparison.Ordinal))
                return null;
            return host;
        }
    }
}
