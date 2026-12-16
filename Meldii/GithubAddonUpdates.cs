using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Meldii.DataStructures;
using Meldii.Views;

namespace Meldii
{
    /// <summary>
    /// Optional GitHub release check. HttpClient is created only after CheckGitHubUpdates is true.
    /// </summary>
    public static class GithubAddonUpdates
    {
        public static async Task CheckLibraryAsync(MainViewModel view)
        {
            if (!UpdatesAllowed(view))
                return;

            HttpClient http = null;
            try
            {
                http = CreateClient();
                int found = 0;
                int problems = 0;
                string lastProblem = "";
                AddonMetaData[] addons = view.LocalAddons.ToArray();
                Status(view, "Checking GitHub for addon updates...");

                foreach (AddonMetaData addon in addons)
                {
                    if (!UpdatesAllowed(view))
                        return;

                    string owner;
                    string repo;
                    string page = GithubPageFor(addon);
                    if (!TryParseRepo(page, out owner, out repo))
                    {
                        ClearMarker(addon);
                        continue;
                    }

                    try
                    {
                        ReleaseInfo release = await ReadLatestAsync(http, owner, repo);
                        if (release == null)
                        {
                            problems++;
                            lastProblem = addon.Name + ": no GitHub release.";
                            Debug.WriteLine(lastProblem);
                            ClearMarker(addon);
                            continue;
                        }

                        string remote = StripLeadingV(release.Tag);
                        bool newer = IsNewer(remote, addon.Version);
                        string releasePage = release.PageUrl;
                        if (string.IsNullOrWhiteSpace(releasePage))
                            releasePage = "https://github.com/" + owner + "/" + repo + "/releases";
                        SetMarker(addon, newer ? remote : "", newer ? release.ZipUrl : null, newer ? releasePage : null);
                        if (newer && string.IsNullOrEmpty(release.ZipUrl))
                        {
                            problems++;
                            lastProblem = addon.Name + ": latest release has no zip.";
                            Debug.WriteLine(lastProblem);
                            ClearMarker(addon);
                        }
                        else if (newer)
                        {
                            found++;
                        }
                    }
                    catch (Exception ex)
                    {
                        problems++;
                        lastProblem = Friendly(addon.Name, ex);
                        Debug.WriteLine(lastProblem);
                        Debug.WriteLine(ex.ToString());
                    }
                }

                if (!UpdatesAllowed(view))
                    return;

                if (found > 0 && problems > 0)
                    Status(view, string.Format("{0} GitHub update(s). {1}", found, lastProblem));
                else if (found > 0)
                    Status(view, string.Format("{0} addon(s) have a newer GitHub release.", found));
                else if (problems > 0)
                    Status(view, lastProblem);
                else
                    Status(view, "GitHub check finished. No newer releases.");
            }
            catch (Exception ex)
            {
                string message = Friendly("GitHub", ex);
                Debug.WriteLine(message);
                Debug.WriteLine(ex.ToString());
                Status(view, message);
            }
            finally
            {
                if (http != null)
                    http.Dispose();
            }
        }

        public static void OpenReleasePage(AddonMetaData addon)
        {
            if (addon == null)
                return;
            string url = addon.ReleasePageUrl;
            string owner;
            string repo;
            if (string.IsNullOrWhiteSpace(url) && TryParseRepo(addon.UpdateURL, out owner, out repo))
                url = "https://github.com/" + owner + "/" + repo + "/releases";
            if (string.IsNullOrWhiteSpace(url))
                return;
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = url,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Open release page: " + ex.Message);
            }
        }

        public static async Task<bool> UpdateAddonAsync(MainViewModel view, AddonMetaData addon)
        {
            if (!UpdatesAllowed(view) || addon == null || !addon.HasGithubUpdate)
                return false;
            if (string.IsNullOrWhiteSpace(addon.DownloadURL) || !IsGitHubDownload(addon.DownloadURL))
            {
                Status(view, addon.Name + ": no GitHub zip to download.");
                return false;
            }

            HttpClient http = null;
            try
            {
                SetUpdating(addon, true);
                Status(view, "Downloading " + addon.Name + " " + addon.AvailableVersion + "...");
                http = CreateClient();
                string library = MeldiiSettings.Self.AddonLibaryPath;
                if (string.IsNullOrWhiteSpace(library))
                {
                    Status(view, "Set an addon library folder before updating.");
                    return false;
                }
                Directory.CreateDirectory(library);

                string fileName = FileNameFromUrl(addon.DownloadURL);
                if (string.IsNullOrEmpty(fileName))
                    fileName = SafeFile(addon.Name) + "-" + SafeFile(addon.AvailableVersion) + ".zip";
                string dest = Path.Combine(library, fileName);
                string temp = dest + ".partial";

                using (HttpResponseMessage response = await http.GetAsync(addon.DownloadURL))
                {
                    if (response.StatusCode == HttpStatusCode.Forbidden || (int)response.StatusCode == 429)
                    {
                        string limited = addon.Name + ": GitHub rate limit (HTTP 403). Try again later.";
                        Debug.WriteLine(limited);
                        Status(view, limited);
                        return false;
                    }
                    if (!response.IsSuccessStatusCode)
                    {
                        string message = addon.Name + ": download failed (" + (int)response.StatusCode + ").";
                        Debug.WriteLine(message);
                        Status(view, message);
                        return false;
                    }
                    using (Stream input = await response.Content.ReadAsStreamAsync())
                    using (FileStream output = File.Create(temp))
                    {
                        await input.CopyToAsync(output);
                    }
                }

                if (MelderInfoDocument.Inspect(temp) != ZipIniState.Present)
                {
                    TryDelete(temp);
                    Status(view, addon.Name + ": downloaded zip has no melder_info.ini.");
                    Debug.WriteLine(addon.Name + ": downloaded zip has no melder_info.ini.");
                    return false;
                }

                bool ok = false;
                string finish = null;
                Action swap = delegate
                {
                    bool wasInstalled = addon.IsEnabled;
                    if (wasInstalled && !AddonProviders.AddonManager.Self.UninstallAddon(addon))
                    {
                        TryDelete(temp);
                        finish = "Could not uninstall the old " + addon.Name + ". The download was discarded.";
                        return;
                    }

                    AddonProviders.AddonManager.Self.WithoutWatcher(delegate
                    {
                        if (File.Exists(dest))
                            File.Delete(dest);
                        File.Move(temp, dest);
                        if (!string.IsNullOrEmpty(addon.ZipName)
                            && !string.Equals(Path.GetFullPath(addon.ZipName), Path.GetFullPath(dest), StringComparison.OrdinalIgnoreCase)
                            && File.Exists(addon.ZipName))
                        {
                            File.Delete(addon.ZipName);
                        }
                    });

                    AddonProviders.AddonManager.Self.ReloadZip(dest);
                    AddonMetaData installed = view.LocalAddons.FirstOrDefault(x =>
                        string.Equals(x.ZipName, dest, StringComparison.OrdinalIgnoreCase));
                    if (wasInstalled && installed != null)
                        installed.IsEnabled = true;
                    finish = "Updated " + addon.Name + " to " + addon.AvailableVersion + ". The old zip was removed from the library.";
                    ok = true;
                };

                if (App.Current != null && !App.Current.Dispatcher.CheckAccess())
                    App.Current.Dispatcher.Invoke(swap);
                else
                    swap();
                Status(view, finish);
                return ok;
            }
            catch (Exception ex)
            {
                string message = Friendly(addon.Name, ex);
                Debug.WriteLine(message);
                Debug.WriteLine(ex.ToString());
                Status(view, message);
                return false;
            }
            finally
            {
                SetUpdating(addon, false);
                if (http != null)
                    http.Dispose();
            }
        }

        private static bool UpdatesAllowed(MainViewModel view)
        {
            return view != null && MeldiiSettings.Self != null && MeldiiSettings.Self.CheckGitHubUpdates;
        }

        private static HttpClient CreateClient()
        {
            var http = new HttpClient();
            http.Timeout = TimeSpan.FromSeconds(30);
            http.DefaultRequestHeaders.UserAgent.ParseAdd("Meldii");
            return http;
        }

        private static string GithubPageFor(AddonMetaData addon)
        {
            return addon.UpdateURL;
        }

        public static bool TryParseRepo(string url, out string owner, out string repo)
        {
            owner = "";
            repo = "";
            if (string.IsNullOrWhiteSpace(url))
                return false;
            Uri uri;
            if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out uri))
                return false;
            if (!uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase))
                return false;
            if (!uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase))
                return false;

            string[] parts = uri.AbsolutePath.Trim('/').Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2)
                return false;
            owner = parts[0];
            repo = parts[1];
            if (repo.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
                repo = repo.Substring(0, repo.Length - 4);
            if (owner.Length == 0 || repo.Length == 0)
                return false;
            if (parts.Length == 2)
                return true;
            if (parts.Length == 3 && parts[2].Equals("releases", StringComparison.OrdinalIgnoreCase))
                return true;
            if (parts.Length == 4 && parts[2].Equals("releases", StringComparison.OrdinalIgnoreCase) && parts[3].Equals("latest", StringComparison.OrdinalIgnoreCase))
                return true;
            return false;
        }

        private static async Task<ReleaseInfo> ReadLatestAsync(HttpClient http, string owner, string repo)
        {
            string api = "https://api.github.com/repos/" + Uri.EscapeDataString(owner) + "/" + Uri.EscapeDataString(repo) + "/releases/latest";
            using (HttpResponseMessage response = await http.GetAsync(api))
            {
                if (response.StatusCode == HttpStatusCode.NotFound)
                    return null;
                if (response.StatusCode == HttpStatusCode.Forbidden || (int)response.StatusCode == 429)
                    throw new HttpRequestException("HTTP 403");
                if (!response.IsSuccessStatusCode)
                    throw new HttpRequestException("HTTP " + (int)response.StatusCode);

                string json = await response.Content.ReadAsStringAsync();
                GitHubRelease release = JsonSerializer.Deserialize<GitHubRelease>(json);
                if (release == null || string.IsNullOrWhiteSpace(release.TagName))
                    return null;

                string zip = null;
                if (release.Assets != null)
                {
                    foreach (GitHubAsset asset in release.Assets)
                    {
                        if (asset == null || string.IsNullOrWhiteSpace(asset.Name) || string.IsNullOrWhiteSpace(asset.BrowserDownloadUrl))
                            continue;
                        if (!asset.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                            continue;
                        if (!IsGitHubDownload(asset.BrowserDownloadUrl))
                            continue;
                        zip = asset.BrowserDownloadUrl;
                        break;
                    }
                }

                return new ReleaseInfo { Tag = release.TagName.Trim(), ZipUrl = zip, PageUrl = release.HtmlUrl };
            }
        }

        private static bool IsGitHubDownload(string url)
        {
            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri))
                return false;
            if (!uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase))
                return false;
            return uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase)
                || uri.Host.EndsWith(".githubusercontent.com", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsNewer(string remote, string local)
        {
            string remoteText = StripLeadingV(remote);
            string localText = StripLeadingV(local);
            Version remoteVersion;
            Version localVersion;
            if (TryParseVersion(remoteText, out remoteVersion) && TryParseVersion(localText, out localVersion))
                return remoteVersion > localVersion;
            return string.Compare(remoteText, localText, StringComparison.OrdinalIgnoreCase) > 0;
        }

        private static string StripLeadingV(string value)
        {
            string text = (value ?? "").Trim();
            if (text.Length > 1 && (text[0] == 'v' || text[0] == 'V'))
                text = text.Substring(1).Trim();
            return text;
        }

        private static bool TryParseVersion(string text, out Version version)
        {
            version = null;
            if (string.IsNullOrWhiteSpace(text))
                return false;
            var digits = new System.Text.StringBuilder();
            int dots = 0;
            bool started = false;
            foreach (char c in text)
            {
                if (char.IsDigit(c))
                {
                    digits.Append(c);
                    started = true;
                }
                else if (c == '.' && started && dots < 3)
                {
                    digits.Append('.');
                    dots++;
                    started = false;
                }
                else if (started)
                {
                    break;
                }
                else
                {
                    return false;
                }
            }
            string parsed = digits.ToString().Trim('.');
            if (parsed.Length == 0)
                return false;
            if (parsed.IndexOf('.') < 0)
                parsed += ".0";
            return Version.TryParse(parsed, out version);
        }

        private static void SetMarker(AddonMetaData addon, string available, string zipUrl, string pageUrl)
        {
            Action apply = delegate
            {
                addon.DownloadURL = zipUrl;
                addon.ReleasePageUrl = pageUrl;
                addon.AvailableVersion = available ?? "";
                addon.IsUptoDate = string.IsNullOrEmpty(available);
            };
            if (App.Current != null && !App.Current.Dispatcher.CheckAccess())
                App.Current.Dispatcher.Invoke(apply);
            else
                apply();
        }

        private static void ClearMarker(AddonMetaData addon)
        {
            SetMarker(addon, "", null, null);
        }

        private static void SetUpdating(AddonMetaData addon, bool updating)
        {
            Action apply = delegate { addon.IsUpdating = updating; };
            if (App.Current != null && !App.Current.Dispatcher.CheckAccess())
                App.Current.Dispatcher.Invoke(apply);
            else
                apply();
        }

        private static string Friendly(string name, Exception ex)
        {
            var http = ex as HttpRequestException;
            if (http != null && http.Message != null && http.Message.IndexOf("403", StringComparison.Ordinal) >= 0)
                return name + ": GitHub rate limit (HTTP 403). Try again later.";
            if (ex is TaskCanceledException || ex is TimeoutException)
                return name + ": GitHub did not answer in time.";
            if (ex is HttpRequestException || ex is IOException)
                return name + ": could not reach GitHub. You may be offline.";
            return name + ": GitHub check failed.";
        }

        private static string FileNameFromUrl(string url)
        {
            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri))
                return "";
            string name = Path.GetFileName(uri.LocalPath);
            if (string.IsNullOrEmpty(name) || name.IndexOf("..", StringComparison.Ordinal) >= 0)
                return "";
            foreach (char c in Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            return name;
        }

        private static string SafeFile(string value)
        {
            string text = string.IsNullOrWhiteSpace(value) ? "addon" : value.Trim();
            foreach (char c in Path.GetInvalidFileNameChars())
                text = text.Replace(c, '_');
            return text;
        }

        private static void Status(MainViewModel view, string text)
        {
            if (view == null)
                return;
            Action apply = delegate { view.StatusMessage = text; };
            if (App.Current != null && !App.Current.Dispatcher.CheckAccess())
                App.Current.Dispatcher.Invoke(apply);
            else
                apply();
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                    File.Delete(path);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
        }

        private class ReleaseInfo
        {
            public string Tag;
            public string ZipUrl;
            public string PageUrl;
        }

        private class GitHubRelease
        {
            [JsonPropertyName("tag_name")]
            public string TagName { get; set; }
            [JsonPropertyName("html_url")]
            public string HtmlUrl { get; set; }
            [JsonPropertyName("assets")]
            public List<GitHubAsset> Assets { get; set; }
        }

        private class GitHubAsset
        {
            [JsonPropertyName("name")]
            public string Name { get; set; }
            [JsonPropertyName("browser_download_url")]
            public string BrowserDownloadUrl { get; set; }
        }
    }
}
