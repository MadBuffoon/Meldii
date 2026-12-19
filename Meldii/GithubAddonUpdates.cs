using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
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
                    string oldZip = addon.ZipName ?? "";
                    bool sameFile = SamePath(oldZip, dest);

                    if (wasInstalled)
                    {
                        if (!AddonProviders.AddonManager.Self.UninstallAddon(addon))
                        {
                            TryDelete(temp);
                            finish = "Could not uninstall the old " + addon.Name + ". The download was discarded.";
                            return;
                        }
                        addon.SetEnabledState(false);
                    }

                    bool removed = false;
                    AddonProviders.AddonManager.Self.WithoutWatcher(delegate
                    {
                        if (!DeleteZipAndConfirm(oldZip) || (!sameFile && !DeleteZipAndConfirm(dest)))
                        {
                            finish = addon.Name + ": could not remove the old zip from the library. It may be open in another program. The download was discarded.";
                            return;
                        }

                        RemoveListedZip(view, oldZip);
                        if (!sameFile)
                            RemoveListedZip(view, dest);
                        if (view.LocalAddons != null && view.LocalAddons.Contains(addon))
                            view.LocalAddons.Remove(addon);
                        removed = true;
                    });

                    if (!removed)
                    {
                        TryDelete(temp);
                        if (string.IsNullOrEmpty(finish))
                            finish = addon.Name + ": could not remove the old zip from the library. The download was discarded.";
                        return;
                    }

                    try
                    {
                        if (File.Exists(dest))
                            File.Delete(dest);
                        File.Move(temp, dest);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine(ex);
                        TryDelete(temp);
                        finish = addon.Name + ": could not save the new zip into the library. The download was discarded.";
                        return;
                    }

                    AddonProviders.AddonManager.Self.ReloadZip(dest);
                    AddonMetaData updated = view.LocalAddons == null
                        ? null
                        : view.LocalAddons.FirstOrDefault(x => x != null && SamePath(x.ZipName, dest));
                    if (updated == null)
                    {
                        finish = addon.Name + ": the new zip is in the library, but Meldii could not load it.";
                        return;
                    }

                    if (wasInstalled)
                    {
                        if (!AddonProviders.AddonManager.Self.InstallAddon(updated))
                        {
                            updated.SetEnabledState(false);
                            finish = addon.Name + ": the new version is in the library, but installing it failed.";
                            return;
                        }
                        updated.SetEnabledState(true);
                    }
                    else
                    {
                        updated.SetEnabledState(false);
                    }

                    finish = "Updated " + addon.Name + " to " + addon.AvailableVersion + ". The old zip was removed from the library.";
                    ok = true;
                };

                if (App.Current != null && !App.Current.Dispatcher.CheckAccess())
                    App.Current.Dispatcher.Invoke(swap);
                else
                    swap();
                if (!string.IsNullOrEmpty(finish))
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
            GitHubRelease release = await FetchLatestAsync(http, owner, repo);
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

        private static async Task<GitHubRelease> FetchLatestAsync(HttpClient http, string owner, string repo)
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
                return JsonSerializer.Deserialize<GitHubRelease>(json);
            }
        }

        private static bool _selfUpdated;

        /// <summary>
        /// Asks GitHub which Meldii release is current. Does not download anything.
        /// HttpClient is created only when Check GitHub for updates is on.
        /// </summary>
        public static async Task<MeldiiReleaseOffer> FindSelfUpdateAsync(MainViewModel view)
        {
            if (!UpdatesAllowed(view) || _selfUpdated)
                return null;

            HttpClient http = null;
            try
            {
                http = CreateClient();
                GitHubRelease release = await FetchLatestAsync(http, "MadBuffoon", "Meldii");
                if (!UpdatesAllowed(view))
                    return null;
                if (release == null || string.IsNullOrWhiteSpace(release.TagName))
                {
                    Debug.WriteLine("Meldii: no GitHub release.");
                    Note(view, "Meldii: no GitHub release.");
                    return null;
                }

                string remote = StripLeadingV(release.TagName);
                string local = RunningVersion();
                if (!IsNewer(remote, local))
                    return null;

                var offer = new MeldiiReleaseOffer();
                offer.RemoteVersion = remote;
                offer.LocalVersion = RunningVersionLabel();
                offer.PageUrl = string.IsNullOrWhiteSpace(release.HtmlUrl)
                    ? "https://github.com/MadBuffoon/Meldii/releases/latest"
                    : release.HtmlUrl;

                string assetName = RunningBuildIsSelfContained() ? "Meldii-selfcontained.exe" : "Meldii.exe";
                GitHubAsset asset = FindAsset(release, assetName);
                if (asset != null && asset.Size > 0 && IsGitHubDownload(asset.BrowserDownloadUrl))
                {
                    offer.DownloadUrl = asset.BrowserDownloadUrl;
                    offer.Size = asset.Size;
                    offer.AssetName = asset.Name;
                }
                return offer;
            }
            catch (Exception ex)
            {
                string message = Friendly("Meldii", ex);
                Debug.WriteLine(message);
                Debug.WriteLine(ex.ToString());
                Note(view, message);
                return null;
            }
            finally
            {
                if (http != null)
                    http.Dispose();
            }
        }

        public static async Task<bool> ApplySelfUpdateAsync(MainViewModel view, MeldiiReleaseOffer offer)
        {
            if (!UpdatesAllowed(view) || offer == null || _selfUpdated)
                return false;

            string exe = Environment.ProcessPath;
            string dir = string.IsNullOrEmpty(exe) ? "" : Path.GetDirectoryName(exe);
            string tmp = string.IsNullOrEmpty(dir) ? "" : Path.Combine(dir, "Meldii.update.tmp");
            bool swapped = false;
            HttpClient http = null;
            try
            {
                if (string.IsNullOrEmpty(exe) || string.IsNullOrEmpty(dir) || !File.Exists(exe))
                {
                    Debug.WriteLine("Meldii update skipped: no program path.");
                    Status(view, "Meldii update skipped.");
                    return false;
                }
                if (string.IsNullOrEmpty(offer.DownloadUrl) || offer.Size <= 0 || !IsGitHubDownload(offer.DownloadUrl))
                {
                    Debug.WriteLine("Meldii update skipped: no matching " + (RunningBuildIsSelfContained() ? "Meldii-selfcontained.exe" : "Meldii.exe") + " asset.");
                    Status(view, "Meldii update skipped.");
                    return false;
                }

                Status(view, "Downloading Meldii v" + offer.RemoteVersion + "...");
                http = CreateClient();
                TryDelete(tmp);
                using (HttpResponseMessage response = await http.GetAsync(offer.DownloadUrl, HttpCompletionOption.ResponseHeadersRead))
                {
                    if (response.StatusCode == HttpStatusCode.Forbidden || (int)response.StatusCode == 429)
                        throw new HttpRequestException("HTTP 403");
                    if (!response.IsSuccessStatusCode)
                        throw new HttpRequestException("HTTP " + (int)response.StatusCode);

                    using (Stream input = await response.Content.ReadAsStreamAsync())
                    using (FileStream output = File.Create(tmp))
                    {
                        byte[] buffer = new byte[81920];
                        long got = 0;
                        int lastPercent = -1;
                        int read;
                        while ((read = await input.ReadAsync(buffer, 0, buffer.Length)) > 0)
                        {
                            await output.WriteAsync(buffer, 0, read);
                            got += read;
                            int percent = (int)Math.Min(100, got * 100 / offer.Size);
                            if (percent != lastPercent)
                            {
                                lastPercent = percent;
                                Status(view, "Downloading Meldii v" + offer.RemoteVersion + "... " + percent + "%");
                            }
                        }
                    }
                }

                var info = new FileInfo(tmp);
                if (!info.Exists || info.Length != offer.Size || !IsValidPe(tmp))
                {
                    Debug.WriteLine("Meldii update skipped: download size " + (info.Exists ? info.Length.ToString() : "missing") + ", expected " + offer.Size + ".");
                    Status(view, "Meldii update skipped.");
                    return false;
                }

                swapped = SwapExe(exe, tmp);
                if (!swapped || !File.Exists(exe))
                {
                    Debug.WriteLine("Meldii update skipped: could not replace " + exe);
                    Status(view, "Meldii update skipped.");
                    return false;
                }

                _selfUpdated = true;
                Status(view, "Meldii updated to v" + offer.RemoteVersion + ". Restarting...");
                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.ToString());
                if (ex is HttpRequestException || ex is TaskCanceledException || ex is TimeoutException || ex is IOException)
                    Status(view, Friendly("Meldii", ex));
                else
                    Status(view, "Meldii update skipped.");
                return false;
            }
            finally
            {
                if (!swapped)
                    TryDelete(tmp);
                if (http != null)
                    http.Dispose();
            }
        }

        public static void CleanupSelfUpdateFiles()
        {
            try
            {
                string exe = Environment.ProcessPath;
                if (string.IsNullOrEmpty(exe))
                    return;
                string dir = Path.GetDirectoryName(exe);
                if (string.IsNullOrEmpty(dir))
                    return;
                // The previous instance may still be exiting, and Windows keeps Meldii.old.exe locked until it does.
                TryDeleteWithRetry(Path.Combine(dir, "Meldii.old.exe"), 20, 150);
                TryDelete(Path.Combine(dir, "Meldii.update.tmp"));
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Meldii cleanup: " + ex.Message);
            }
        }

        private static bool SwapExe(string exePath, string tmpPath)
        {
            string oldPath = Path.Combine(Path.GetDirectoryName(exePath), "Meldii.old.exe");
            bool renamed = false;
            try
            {
                if (File.Exists(oldPath))
                    File.Delete(oldPath);
                File.Move(exePath, oldPath);
                renamed = true;
                File.Move(tmpPath, exePath);
                return File.Exists(exePath);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Meldii swap: " + ex);
                if (renamed && !File.Exists(exePath) && File.Exists(oldPath))
                {
                    try
                    {
                        File.Move(oldPath, exePath);
                    }
                    catch (Exception moveBack)
                    {
                        Debug.WriteLine("Meldii rollback: " + moveBack);
                        try
                        {
                            if (!File.Exists(exePath))
                                File.Copy(oldPath, exePath);
                        }
                        catch (Exception copyBack)
                        {
                            Debug.WriteLine("Meldii rollback copy: " + copyBack);
                        }
                    }
                }
                return false;
            }
        }

        private static bool IsValidPe(string path)
        {
            try
            {
                using (FileStream stream = File.OpenRead(path))
                {
                    if (stream.Length < 64)
                        return false;
                    byte[] dos = new byte[64];
                    if (stream.Read(dos, 0, 64) != 64)
                        return false;
                    if (dos[0] != (byte)'M' || dos[1] != (byte)'Z')
                        return false;
                    int pe = dos[0x3C] | (dos[0x3D] << 8) | (dos[0x3E] << 16) | (dos[0x3F] << 24);
                    if (pe < 0 || pe > stream.Length - 4)
                        return false;
                    stream.Position = pe;
                    byte[] sig = new byte[4];
                    if (stream.Read(sig, 0, 4) != 4)
                        return false;
                    return sig[0] == (byte)'P' && sig[1] == (byte)'E' && sig[2] == 0 && sig[3] == 0;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Meldii PE check: " + ex.Message);
                return false;
            }
        }

        // The framework-dependent exe is about 5 MB. The self-contained exe is about 70 MB.
        private static bool RunningBuildIsSelfContained()
        {
            try
            {
                string path = Environment.ProcessPath;
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                    return false;
                return new FileInfo(path).Length >= 40L * 1024 * 1024;
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Meldii build kind: " + ex.Message);
                return false;
            }
        }

        private static GitHubAsset FindAsset(GitHubRelease release, string name)
        {
            if (release == null || release.Assets == null || string.IsNullOrEmpty(name))
                return null;
            foreach (GitHubAsset asset in release.Assets)
            {
                if (asset == null || string.IsNullOrWhiteSpace(asset.Name) || string.IsNullOrWhiteSpace(asset.BrowserDownloadUrl))
                    continue;
                if (asset.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                    return asset;
            }
            return null;
        }

        private static string RunningVersion()
        {
            try
            {
                Version version = Assembly.GetExecutingAssembly().GetName().Version;
                if (version != null)
                    return version.ToString();
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Meldii version: " + ex.Message);
            }
            return "0.0";
        }

        private static string RunningVersionLabel()
        {
            try
            {
                Version version = Assembly.GetExecutingAssembly().GetName().Version;
                if (version == null)
                    return "0.0";
                if (version.Revision > 0)
                    return version.ToString();
                if (version.Build >= 0)
                    return version.ToString(3);
                return version.ToString();
            }
            catch (Exception)
            {
                return RunningVersion();
            }
        }

        private static void Note(MainViewModel view, string text)
        {
            if (view == null || string.IsNullOrEmpty(text))
                return;
            Action apply = delegate
            {
                if (string.IsNullOrEmpty(view.StatusMessage))
                    view.StatusMessage = text;
                else if (view.StatusMessage.IndexOf(text, StringComparison.Ordinal) < 0)
                    view.StatusMessage = view.StatusMessage.TrimEnd() + " " + text;
            };
            if (App.Current != null && !App.Current.Dispatcher.CheckAccess())
                App.Current.Dispatcher.Invoke(apply);
            else
                apply();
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

        private static bool SamePath(string left, string right)
        {
            if (string.IsNullOrEmpty(left) || string.IsNullOrEmpty(right))
                return false;
            try
            {
                return string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
            }
        }

        private static void RemoveListedZip(MainViewModel view, string path)
        {
            if (view == null || view.LocalAddons == null || string.IsNullOrEmpty(path))
                return;
            AddonMetaData[] matches = view.LocalAddons.Where(x => x != null && SamePath(x.ZipName, path)).ToArray();
            foreach (AddonMetaData item in matches)
                view.LocalAddons.Remove(item);
        }

        private static bool DeleteZipAndConfirm(string path)
        {
            if (string.IsNullOrEmpty(path))
                return true;

            DateTime until = DateTime.UtcNow.AddSeconds(2);
            while (true)
            {
                try
                {
                    if (!File.Exists(path))
                        return true;
                    File.Delete(path);
                    if (!File.Exists(path))
                        return true;
                }
                catch (Exception ex)
                {
                    Debug.WriteLine("Waiting to delete " + path + ": " + ex.Message);
                }

                if (DateTime.UtcNow >= until)
                {
                    try
                    {
                        return !File.Exists(path);
                    }
                    catch (Exception)
                    {
                        return false;
                    }
                }
                System.Threading.Thread.Sleep(100);
            }
        }

        private static void TryDeleteWithRetry(string path, int attempts, int delayMs)
        {
            for (int i = 0; i < attempts; i++)
            {
                try
                {
                    if (string.IsNullOrEmpty(path) || !File.Exists(path))
                        return;
                    File.Delete(path);
                    return;
                }
                catch (Exception ex)
                {
                    Debug.WriteLine("Meldii cleanup: " + ex.Message);
                    if (i == attempts - 1)
                        return;
                    System.Threading.Thread.Sleep(delayMs);
                }
            }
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
            [JsonPropertyName("size")]
            public long Size { get; set; }
        }
    }

    public class MeldiiReleaseOffer
    {
        public string RemoteVersion;
        public string LocalVersion;
        public string PageUrl;
        public string DownloadUrl;
        public long Size;
        public string AssetName;
    }
}
