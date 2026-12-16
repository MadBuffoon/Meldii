using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Windows;
using Meldii.DataStructures;
using Meldii.Views;
using Meldii.Windows;

namespace Meldii.AddonProviders
{
    public class AddonManager
    {
        public static AddonManager Self = null;
        private MainViewModel MainView = null;
        private FileSystemWatcher AddonLibaryWatcher = null;
        private readonly List<string> ZipsMissingIni = new List<string>();
        private readonly HashSet<string> DeclinedIni = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private bool PromptingMissingIni = false;

        public AddonManager(MainViewModel mainView)
        {
            Self = this;
            MainView = mainView;

            GetLocalAddons();
            GetInstalledAddons();
            SetupFolderWatchers();

            int count = MainView.LocalAddons.Count;
            MainView.StatusMessage = count == 0
                ? "Library is empty. Drop a .zip onto the window to add an addon."
                : string.Format("{0} addons in the library. Drop a .zip onto the window to add another.", count);
        }

        public void GetInstalledAddons()
        {
            try
            {
                GetMelderInstalledAddons(Path.Combine(Statics.AddonsFolder, "melder_addons"));
                if (Statics.IsFirefallInstallValid(MeldiiSettings.Self.FirefallInstallPath))
                    GetMelderInstalledAddons(Path.Combine(MeldiiSettings.Self.FirefallInstallPath, Statics.ModDataStoreReltivePath));
            }
            catch (Exception ex)
            {
                Debug.WriteLine("GetInstalledAddons: " + ex.Message);
            }
        }

        public void GetLocalAddons()
        {
            MainView.StatusMessage = "Discovering addon library";
            MainView.LocalAddons.Clear();

            string path = MeldiiSettings.Self.AddonLibaryPath;
            if (string.IsNullOrWhiteSpace(path))
            {
                MainView.StatusMessage = "Set an addon library folder in Settings.";
                return;
            }

            try
            {
                if (!Directory.Exists(path))
                    Directory.CreateDirectory(path);

                ZipsMissingIni.Clear();
                foreach (string fileName in Directory.GetFiles(path, "*.zip"))
                {
                    AddonMetaData addon = ParseZipForIni(fileName);
                    if (addon == null)
                    {
                        if (!DeclinedIni.Contains(fileName) && MelderInfoDocument.Inspect(fileName) == ZipIniState.Missing)
                            ZipsMissingIni.Add(fileName);
                        continue;
                    }

                    addon.ZipName = fileName;
                    addon.CheckIfAddonOrMod();
                    MainView.LocalAddons.Add(addon);
                }
                ScheduleMissingIniPrompt();

                MainView.StatusMessage = MainView.LocalAddons.Count == 0
                    ? "Library is empty. Drop a .zip onto the window to add an addon."
                    : string.Format("{0} addons in the library. Drop a .zip onto the window to add another.", MainView.LocalAddons.Count);
            }
            catch (Exception)
            {
                MainView.StatusMessage = "Could not open the addon library folder. Check the path in Settings.";
            }
        }

        public void GetMelderInstalledAddons(string path)
        {
            MainView.StatusMessage = "Discovering installed addons...";

            if (!Directory.Exists(path))
            {
                Directory.CreateDirectory(path);
                return;
            }

            foreach (string fileName in Directory.GetFiles(path, "*.ini"))
            {
                try
                {
                    using (TextReader reader = File.OpenText(fileName))
                    {
                        var addon = new AddonMetaData();
                        addon.ReadFromIni(reader);

                        var fullAddon = GetAddonLocalByNameAndVersion(addon.Name, addon.Version);
                        if (fullAddon != null)
                        {
                            fullAddon.IsEnabled = true;
                            fullAddon.InstalledFilesList = addon.InstalledFilesList;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine("Installed addon ini skipped: " + ex.Message);
                }
            }
        }

        public static AddonMetaData ParseZipForIni(string path)
        {
            try
            {
                using (ZipArchive zip = ZipFile.OpenRead(path))
                {
                    foreach (ZipArchiveEntry entry in zip.Entries)
                    {
                        if (string.IsNullOrEmpty(entry.Name))
                            continue;
                        if (entry.FullName.IndexOf(Statics.MelderInfoFileName, StringComparison.OrdinalIgnoreCase) < 0)
                            continue;

                        using (var reader = new StreamReader(entry.Open()))
                        {
                            var addon = new AddonMetaData();
                            addon.ReadFromIni(reader);
                            return addon;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("ParseZipForIni: " + ex.Message);
            }

            return null;
        }

        public AddonMetaData GetAddonLocalByNameAndVersion(string name, string version)
        {
            if (MainView.LocalAddons == null || MainView.LocalAddons.Count == 0)
                return null;

            return MainView.LocalAddons.FirstOrDefault(x => x.Name == name && x.Version == version);
        }

        public bool InstallAddon(AddonMetaData addon)
        {
            if (addon == null)
                return false;

            if (!Statics.IsFirefallInstallValid(MeldiiSettings.Self.FirefallInstallPath))
            {
                MainWindow.ShowAlert("Error: Invalid path to Firefall install!",
                    string.Format("\"{0}\" is not a valid Firefall install\nPlease go to settings and set the path to your Firefall install",
                    MeldiiSettings.Self.FirefallInstallPath));
                return false;
            }

            try
            {
                MainView.StatusMessage = string.Format("Installing {0}", addon.Name);

                if (addon.InstalledFilesList == null)
                    addon.InstalledFilesList = new List<string>();
                addon.InstalledFilesList.Clear();

                if (addon.IngoreFileList == null)
                    addon.IngoreFileList = new List<string>();
                if (addon.RemoveFilesList == null)
                    addon.RemoveFilesList = new List<string>();

                string dest = addon.IsAddon ? Statics.AddonsFolder : Statics.GetPathForMod(addon.Destination);
                string installInfoDir = addon.IsAddon
                    ? Path.Combine(Statics.AddonsFolder, "melder_addons")
                    : Path.Combine(MeldiiSettings.Self.FirefallInstallPath, Statics.ModDataStoreReltivePath);
                string installInfoDest = Path.Combine(installInfoDir, Path.GetFileName(addon.ZipName) + ".ini");

                Directory.CreateDirectory(dest);
                Directory.CreateDirectory(installInfoDir);

                if (!addon.IsAddon)
                    BackupAndRemoveModFiles(addon, dest);

                using (ZipArchive zip = ZipFile.OpenRead(addon.ZipName))
                {
                    foreach (ZipArchiveEntry entry in zip.Entries)
                    {
                        if (string.IsNullOrEmpty(entry.Name))
                            continue;

                        string entryName = entry.FullName;
                        var hits = addon.IngoreFileList.Find(x => entryName.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0);
                        if (hits == null || hits.Length == 0 && Statics.IsPathSafe(dest))
                        {
                            AddonZip.ExtractEntry(entry, dest, true);

                            string installedPath = entryName.Replace('/', '\\');
                            if (addon.Destination != null && !installedPath.Contains(addon.Destination))
                                installedPath = Path.Combine(addon.Destination, entryName.Replace('/', '\\'));

                            addon.InstalledFilesList.Add(installedPath);
                        }
                    }
                }

                addon.WriteToIni(installInfoDest);
                MainView.StatusMessage = string.Format("{0} installed", addon.Name);
                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                MainWindow.ShowAlert("Install error", "Could not install " + addon.Name + ".\n" + ex.Message);
                return false;
            }
        }

        private void BackupAndRemoveModFiles(AddonMetaData addon, string dest)
        {
            string backuppath = Statics.GetBackupPathForMod(Path.GetFileNameWithoutExtension(addon.ZipName));
            string backupDir = Path.GetDirectoryName(backuppath);
            if (!string.IsNullOrEmpty(backupDir))
                Directory.CreateDirectory(backupDir);

            if (File.Exists(backuppath) && Statics.IsPathSafe(backuppath))
                File.Delete(backuppath);

            var added = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (ZipArchive backup = ZipFile.Open(backuppath, ZipArchiveMode.Create))
            {
                foreach (string file in addon.RemoveFilesList)
                {
                    string relative = file ?? "";
                    if (!string.IsNullOrEmpty(addon.Destination))
                        relative = relative.ToLower().Replace(addon.Destination.ToLower(), "");
                    AddBackupFile(backup, added, Path.Combine(dest, relative));
                }

                using (ZipArchive zip = ZipFile.OpenRead(addon.ZipName))
                {
                    foreach (ZipArchiveEntry entry in zip.Entries)
                    {
                        if (string.IsNullOrEmpty(entry.Name) || !AddonZip.IsSafeEntryName(entry.FullName))
                            continue;
                        AddBackupFile(backup, added, Path.Combine(dest, entry.FullName.Replace('/', Path.DirectorySeparatorChar)));
                    }
                }
            }

            foreach (string file in addon.RemoveFilesList)
            {
                string relative = file ?? "";
                if (!string.IsNullOrEmpty(addon.Destination))
                    relative = relative.ToLower().Replace(addon.Destination.ToLower(), "");
                string modFilePath = Path.Combine(dest, relative);
                if (File.Exists(modFilePath) && Statics.IsPathSafe(modFilePath))
                {
                    Debug.WriteLine("Install, removing file: " + modFilePath);
                    File.Delete(modFilePath);
                }
            }
        }

        private static void AddBackupFile(ZipArchive backup, HashSet<string> added, string modFilePath)
        {
            if (!File.Exists(modFilePath) || !Statics.IsPathSafe(modFilePath))
                return;

            string systemDir = Statics.GetFirefallSystemDir();
            string relative = modFilePath;
            if (relative.StartsWith(systemDir, StringComparison.OrdinalIgnoreCase))
                relative = relative.Substring(systemDir.Length);

            relative = relative.Replace('\\', '/').TrimStart('/');
            if (string.IsNullOrEmpty(relative) || !added.Add(relative))
                return;

            Debug.WriteLine("Install, backing up file: " + modFilePath);
            backup.CreateEntryFromFile(modFilePath, relative);
        }

        public bool UninstallAddon(AddonMetaData addon)
        {
            if (addon == null)
                return false;

            try
            {
                MainView.StatusMessage = string.Format("Uninstalling {0}", addon.Name);
                if (addon.InstalledFilesList == null)
                    addon.InstalledFilesList = new List<string>();

                if (addon.IsAddon)
                {
                    foreach (string filePath in addon.InstalledFilesList)
                    {
                        string path = filePath ?? "";
                        if (path.StartsWith("Addons/"))
                            path = path.Replace("Addons/", "");

                        path = Statics.FixPathSlashes(Path.Combine(Statics.AddonsFolder, filePath ?? ""));
                        if (File.Exists(path) && Statics.IsPathSafe(path))
                            File.Delete(path);
                        else if (Directory.Exists(path) && Statics.IsPathSafe(path) && Directory.GetFiles(path).Length == 0)
                            Directory.Delete(path, true);
                    }

                    string infoPath = Path.Combine(Statics.AddonsFolder, "melder_addons", Path.GetFileName(addon.ZipName) + ".ini");
                    if (File.Exists(infoPath) && Statics.IsPathSafe(infoPath))
                        File.Delete(infoPath);
                }
                else
                {
                    foreach (string filePath in addon.InstalledFilesList)
                    {
                        string modFilePath = Statics.FixPathSlashes(Path.Combine(MeldiiSettings.Self.FirefallInstallPath ?? "", "system", filePath ?? ""));
                        if (File.Exists(modFilePath) && Statics.IsPathSafe(modFilePath))
                        {
                            Debug.WriteLine("Uninstall, Deleting file: " + modFilePath);
                            File.Delete(modFilePath);
                        }
                    }

                    string backUpFilePath = Statics.GetBackupPathForMod(Path.GetFileNameWithoutExtension(addon.ZipName));
                    if (File.Exists(backUpFilePath))
                    {
                        string systemDir = Path.Combine(MeldiiSettings.Self.FirefallInstallPath ?? "", "system");
                        using (ZipArchive backUp = ZipFile.OpenRead(backUpFilePath))
                        {
                            foreach (ZipArchiveEntry entry in backUp.Entries)
                                AddonZip.ExtractEntry(entry, systemDir, false);
                        }
                    }

                    string infoPath = Path.Combine(
                        Path.Combine(MeldiiSettings.Self.FirefallInstallPath ?? "", Statics.ModDataStoreReltivePath),
                        Path.GetFileName(addon.ZipName) + ".ini");
                    if (File.Exists(infoPath) && Statics.IsPathSafe(infoPath))
                        File.Delete(infoPath);
                }

                MainView.StatusMessage = string.Format("{0} uninstalled", addon.Name);
                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                MainWindow.ShowAlert("Uninstall error", "Could not uninstall " + addon.Name + ".\n" + ex.Message);
                return false;
            }
        }

        public async void DeleteAddonFromLibrary(int selectedAddonIndex)
        {
            if (selectedAddonIndex < 0 || selectedAddonIndex >= MainView.LocalAddons.Count)
                return;

            AddonMetaData addon = MainView.LocalAddons[selectedAddonIndex];
            if (addon == null)
                return;

            if (addon.IsEnabled)
            {
                bool result = await MainWindow.ShowMessageDialogYesNo(
                    "Do you want to uninstall this addon?",
                    "The addon is still installed. Select yes to uninstall it, or no to keep it installed and only remove the zip from the library.");

                if (result)
                    UninstallAddon(addon);
            }

            if (File.Exists(addon.ZipName) && !Statics.CheckIfFileIsReadOnly(addon.ZipName))
            {
                try
                {
                    MainView.StatusMessage = string.Format("Removed {0} Ver. {1} from the addon library", addon.Name, addon.Version);
                    File.Delete(addon.ZipName);
                }
                catch (Exception)
                {
                    MainWindow.ShowAlert("Delete", "Could not delete " + addon.ZipName + ". It may be open in another program.");
                }
            }
        }

        public void SetupFolderWatchers()
        {
            if (AddonLibaryWatcher != null)
            {
                AddonLibaryWatcher.EnableRaisingEvents = false;
                AddonLibaryWatcher.Dispose();
                AddonLibaryWatcher = null;
            }

            string path = MeldiiSettings.Self.AddonLibaryPath;
            if (string.IsNullOrWhiteSpace(path))
                return;

            try
            {
                Directory.CreateDirectory(path);
            }
            catch (Exception)
            {
                MainView.StatusMessage = "Could not watch the addon library folder. Check the path in Settings.";
                return;
            }

            AddonLibaryWatcher = new FileSystemWatcher();
            AddonLibaryWatcher.Path = path;
            AddonLibaryWatcher.NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.DirectoryName;
            AddonLibaryWatcher.Filter = "*.zip";
            AddonLibaryWatcher.Created += WatcherAdd;
            AddonLibaryWatcher.Deleted += WatcherRemove;
            AddonLibaryWatcher.EnableRaisingEvents = true;
        }

        private void WatcherAdd(object source, FileSystemEventArgs e)
        {
            int lockWaits = 20;
            try
            {
                while (lockWaits-- > 0 && Statics.IsFileLocked(new FileInfo(e.FullPath)))
                    Thread.Sleep(250);
            }
            catch (Exception)
            {
                return;
            }

            int retries = 3;
            while (retries > 0)
            {
                try
                {
                    AddonMetaData addon = ParseZipForIni(e.FullPath);
                    if (addon == null)
                    {
                        ZipIniState state = MelderInfoDocument.Inspect(e.FullPath);
                        if (state == ZipIniState.Missing && !DeclinedIni.Contains(e.FullPath))
                        {
                            string found = e.FullPath;
                            App.Current.Dispatcher.BeginInvoke((Action)delegate
                            {
                                PromptForMissingIni(new List<string> { found });
                            });
                        }
                        else
                        {
                            App.Current.Dispatcher.Invoke((Action)delegate
                            {
                                MainView.StatusMessage = state == ZipIniState.Unreadable
                                    ? string.Format("Could not open {0}.", Path.GetFileName(e.FullPath))
                                    : string.Format("Skipped {0}. No {1} inside the zip.", Path.GetFileName(e.FullPath), Statics.MelderInfoFileName);
                            });
                        }
                        return;
                    }

                    addon.ZipName = e.FullPath;
                    addon.CheckIfAddonOrMod();

                    App.Current.Dispatcher.Invoke((Action)delegate
                    {
                        if (AlreadyListed(e.FullPath))
                            return;
                        MainView.LocalAddons.Add(addon);
                        MainView.SortAddonList();
                        MainView.StatusMessage = string.Format("Added {0} to the library", addon.Name);
                    });
                    return;
                }
                catch (IOException)
                {
                    retries--;
                    Thread.Sleep(200);
                }
                catch (Exception)
                {
                    break;
                }
            }

            App.Current.Dispatcher.Invoke((Action)delegate
            {
                MainWindow.ShowAlert("Error", string.Format("Failed to open file {0}", e.FullPath));
            });
        }

        private void WatcherRemove(object source, FileSystemEventArgs e)
        {
            if (MainView.LocalAddons == null || MainView.LocalAddons.Count == 0)
                return;

            AddonMetaData addon = MainView.LocalAddons.FirstOrDefault(x => x.ZipName == e.FullPath);
            if (addon == null)
                return;

            addon.IsPendingDelete = true;
            DeclinedIni.Remove(e.FullPath);
            App.Current.Dispatcher.BeginInvoke((Action)delegate
            {
                if (!MainView.LocalAddons.Contains(addon))
                    return;

                int idx = MainView.LocalAddons.IndexOf(addon);
                if (idx >= 0 && idx < MainView.LocalAddons.Count)
                    MainView.LocalAddons.RemoveAt(idx);
            });
        }

        public void WithoutWatcher(Action action)
        {
            bool raise = AddonLibaryWatcher != null && AddonLibaryWatcher.EnableRaisingEvents;
            if (AddonLibaryWatcher != null)
                AddonLibaryWatcher.EnableRaisingEvents = false;
            try
            {
                action();
            }
            finally
            {
                if (AddonLibaryWatcher != null && raise)
                    AddonLibaryWatcher.EnableRaisingEvents = true;
            }
        }

        public void ClearGithubUpdateMarkers()
        {
            if (MainView == null || MainView.LocalAddons == null)
                return;
            foreach (AddonMetaData addon in MainView.LocalAddons.ToArray())
            {
                addon.DownloadURL = null;
                addon.ReleasePageUrl = null;
                addon.AvailableVersion = "";
                addon.IsUptoDate = true;
                addon.IsUpdating = false;
            }
        }

        public void ReloadZip(string zipPath)
        {
            if (string.IsNullOrWhiteSpace(zipPath) || !File.Exists(zipPath))
                return;

            AddonMetaData addon = ParseZipForIni(zipPath);
            if (addon == null)
                return;

            addon.ZipName = zipPath;
            addon.CheckIfAddonOrMod();

            Action apply = delegate
            {
                AddonMetaData existing = MainView.LocalAddons.FirstOrDefault(x =>
                    string.Equals(x.ZipName, zipPath, StringComparison.OrdinalIgnoreCase));
                bool enabled = existing != null && existing.IsEnabled;
                if (existing != null)
                    MainView.LocalAddons.Remove(existing);

                bool previous = Statics.SuppressAddonActions;
                Statics.SuppressAddonActions = true;
                try
                {
                    addon.IsEnabled = enabled;
                }
                finally
                {
                    Statics.SuppressAddonActions = previous;
                }

                MainView.LocalAddons.Add(addon);
                MainView.SortAddonList();
                MainView.StatusMessage = string.Format("Added {0} to the library", addon.Name);
            };

            if (App.Current.Dispatcher.CheckAccess())
                apply();
            else
                App.Current.Dispatcher.Invoke(apply);
        }

        private bool AlreadyListed(string zipPath)
        {
            return MainView.LocalAddons.Any(x => string.Equals(x.ZipName, zipPath, StringComparison.OrdinalIgnoreCase));
        }

        private void ScheduleMissingIniPrompt()
        {
            if (ZipsMissingIni.Count == 0)
                return;

            var batch = new List<string>(ZipsMissingIni);
            ZipsMissingIni.Clear();
            App.Current.Dispatcher.BeginInvoke((Action)delegate
            {
                PromptForMissingIni(batch);
            }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }

        private async void PromptForMissingIni(List<string> zipPaths)
        {
            if (zipPaths == null || zipPaths.Count == 0 || PromptingMissingIni)
            {
                if (zipPaths != null && PromptingMissingIni)
                {
                    foreach (string path in zipPaths)
                    {
                        if (!ZipsMissingIni.Contains(path))
                            ZipsMissingIni.Add(path);
                    }
                    return;
                }
                return;
            }

            PromptingMissingIni = true;
            try
            {
                foreach (string zipPath in zipPaths)
                {
                    if (string.IsNullOrWhiteSpace(zipPath) || DeclinedIni.Contains(zipPath) || !File.Exists(zipPath))
                        continue;
                    if (MelderInfoDocument.Inspect(zipPath) != ZipIniState.Missing)
                    {
                        if (MelderInfoDocument.Inspect(zipPath) == ZipIniState.Present)
                            ReloadZip(zipPath);
                        continue;
                    }

                    bool create = await MainWindow.ShowMessageDialogYesNo(
                        "No addon info",
                        Path.GetFileName(zipPath) + " has no melder_info.ini, so it is not in the list yet.\n\nCreate one now? You can fill in the name and where it should install.");
                    if (!create)
                    {
                        DeclinedIni.Add(zipPath);
                        MainView.StatusMessage = string.Format("Left {0} unchanged.", Path.GetFileName(zipPath));
                        continue;
                    }

                    var editor = new AddonInfoWindow();
                    editor.Owner = MainWindow.Self;
                    editor.PrepareForLibraryZip(zipPath, zipPath, false);
                    bool? saved = editor.ShowDialog();
                    if (saved != true)
                    {
                        DeclinedIni.Add(zipPath);
                        MainView.StatusMessage = string.Format("Left {0} unchanged.", Path.GetFileName(zipPath));
                    }
                }
            }
            finally
            {
                PromptingMissingIni = false;
                if (ZipsMissingIni.Count > 0)
                    ScheduleMissingIniPrompt();
            }
        }
    }
}
