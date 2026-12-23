using System;

namespace Meldii
{
    /// <summary>
    /// Picks a GitHub webpage from addon URL / UPDATEURL metadata.
    /// A valid GitHub URL field wins and keeps that page. Otherwise the repo
    /// page is derived from UPDATEURL, including api.github.com addresses.
    /// </summary>
    public static class GithubPageUrl
    {
        /// <summary>
        /// Returns an https://github.com/... page, or null when neither field
        /// names a GitHub repo. URL is preferred when it is a GitHub webpage.
        /// </summary>
        public static string Resolve(string url, string updateUrl)
        {
            string fromUrl = NormalizeGithubWebpage(url);
            if (!string.IsNullOrEmpty(fromUrl))
                return fromUrl;

            string fromUrlApi = DeriveRepoPage(url);
            if (!string.IsNullOrEmpty(fromUrlApi))
                return fromUrlApi;

            return DeriveRepoPage(updateUrl);
        }

        /// <summary>
        /// Returns an https://github.com page when <paramref name="url"/> is an
        /// http(s) GitHub webpage with an owner and repo. Otherwise null.
        /// </summary>
        public static string NormalizeGithubWebpage(string url)
        {
            Uri uri;
            string[] parts;
            if (!TryReadGithubUri(url, out uri, out parts))
                return null;
            if (!IsGithubWebpageHost(uri.Host))
                return null;
            if (parts.Length < 2)
                return null;

            string owner = parts[0];
            string repo = StripGitSuffix(parts[1]);
            if (owner.Length == 0 || repo.Length == 0)
                return null;

            string path = owner + "/" + repo;
            for (int i = 2; i < parts.Length; i++)
                path += "/" + parts[i];
            return "https://github.com/" + path;
        }

        /// <summary>
        /// Builds https://github.com/owner/repo from a GitHub repo, release, or
        /// api.github.com/repos/owner/repo address. Returns null otherwise.
        /// </summary>
        public static string DeriveRepoPage(string url)
        {
            string owner;
            string repo;
            if (!TryParseOwnerRepo(url, out owner, out repo))
                return null;
            return "https://github.com/" + owner + "/" + repo;
        }

        public static bool TryParseOwnerRepo(string url, out string owner, out string repo)
        {
            owner = "";
            repo = "";
            Uri uri;
            string[] parts;
            if (!TryReadGithubUri(url, out uri, out parts))
                return false;

            if (IsGithubWebpageHost(uri.Host))
            {
                if (parts.Length < 2)
                    return false;
                owner = parts[0];
                repo = StripGitSuffix(parts[1]);
            }
            else if (uri.Host.Equals("api.github.com", StringComparison.OrdinalIgnoreCase))
            {
                if (parts.Length < 3)
                    return false;
                if (!parts[0].Equals("repos", StringComparison.OrdinalIgnoreCase))
                    return false;
                owner = parts[1];
                repo = StripGitSuffix(parts[2]);
            }
            else
            {
                return false;
            }

            if (owner.Length == 0 || repo.Length == 0)
            {
                owner = "";
                repo = "";
                return false;
            }
            return true;
        }

        private static bool TryReadGithubUri(string url, out Uri uri, out string[] parts)
        {
            uri = null;
            parts = new string[0];
            if (string.IsNullOrWhiteSpace(url))
                return false;
            if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out uri))
                return false;
            if (!uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                && !uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
                return false;
            if (string.IsNullOrEmpty(uri.Host))
                return false;

            parts = uri.AbsolutePath.Trim('/').Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            return true;
        }

        private static bool IsGithubWebpageHost(string host)
        {
            return host.Equals("github.com", StringComparison.OrdinalIgnoreCase)
                || host.Equals("www.github.com", StringComparison.OrdinalIgnoreCase);
        }

        private static string StripGitSuffix(string repo)
        {
            if (string.IsNullOrEmpty(repo))
                return "";
            if (repo.EndsWith(".git", StringComparison.OrdinalIgnoreCase) && repo.Length > 4)
                return repo.Substring(0, repo.Length - 4);
            return repo;
        }
    }
}
