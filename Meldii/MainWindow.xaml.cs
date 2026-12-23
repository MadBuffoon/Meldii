using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ControlzEx.Theming;
using MahApps.Metro.Controls;
using MahApps.Metro.Controls.Dialogs;
using Meldii.AddonProviders;
using Meldii.DataStructures;
using Meldii.Views;
using Meldii.Windows;

namespace Meldii
{
    public partial class MainWindow : MetroWindow
    {
        public static MainWindow Self = null;

        public Views.MainViewModel ViewModel = null;
        public AddonManager AddonManager = null;

        public MainWindow()
        {
            Self = this;

            InitializeComponent();
            Statics.InitStaticData();
            MeldiiSettings.Self.Load();
            Statics.EnsureSettings();
            GithubAddonUpdates.CleanupSelfUpdateFiles();

            if (Statics.NeedAdmin() && !Statics.IsAdministrator())
                Statics.RunAsAdmin(Statics.LaunchArgs);

            AddHandler(DragOverEvent, new DragEventHandler(OnFileDragOver), true);
            AddHandler(DropEvent, new DragEventHandler(OnFileDrop), true);
        }

        private void MetroWindow_Loaded(object sender, RoutedEventArgs e)
        {
            ViewModel = new Views.MainViewModel();
            AddonManager = new AddonManager(ViewModel);

            DataContext = ViewModel;
            Statics.AddonManager = AddonManager;

            // Wait until the list has bound before a checkbox click installs or removes files.
            Dispatcher.BeginInvoke(new Action(async () =>
            {
                Statics.SuppressAddonActions = false;
                await RunGitHubChecksAsync();
            }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }

        private void Btt_LaunchFirefall(object sender, RoutedEventArgs e)
        {
            LaunchFirefall();
        }

        public static void LaunchFirefall()
        {
            string install = MeldiiSettings.Self.FirefallInstallPath ?? "";
            string program;
            string arguments;
            if (MeldiiSettings.Self.LaunchFirefallWithSteam)
            {
                program = Statics.SteamLaunchUrl;
                arguments = "";
            }
            else
            {
                Statics.ResolveLaunch(install, out program, out arguments);
            }

            try
            {
                if (MeldiiSettings.Self.CloseExistingLauncherOnLaunch)
                    LauncherCloser.CloseExisting(program, arguments);
                Process child = StartLaunchCommand(program, arguments, install);
                if (MeldiiSettings.Self.CloseMeldiiOnFirefallLaunch)
                {
                    WaitForLauncherDetach(child);
                    Application.Current.Shutdown();
                }
            }
            catch (System.ComponentModel.Win32Exception)
            {
                ShowAlert("Launch error", "Could not start:\n" + program + (string.IsNullOrEmpty(arguments) ? "" : "\n" + arguments));
            }
        }

        private static Process StartLaunchCommand(string program, string arguments, string gamePath)
        {
            string ext = Path.GetExtension(program ?? "");
            bool script = ext.Equals(".cmd", StringComparison.OrdinalIgnoreCase) || ext.Equals(".bat", StringComparison.OrdinalIgnoreCase);
            bool link = ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase);
            bool powershell = (program ?? "").EndsWith("powershell.exe", StringComparison.OrdinalIgnoreCase);
            bool uri = (program ?? "").IndexOf("://", StringComparison.OrdinalIgnoreCase) >= 0;

            var info = new ProcessStartInfo();
            info.FileName = program;
            info.Arguments = arguments ?? "";

            if (powershell)
            {
                // Same start Explorer uses for the ARES shortcut: shell execute, hidden window,
                // working directory = the .ps1 folder. Do not set CreateNoWindow or Verb.
                info.UseShellExecute = true;
                info.WindowStyle = ProcessWindowStyle.Hidden;
                info.WorkingDirectory = PowerShellWorkingDirectory(info.Arguments, gamePath);
            }
            else if (script || link || uri)
            {
                info.UseShellExecute = true;
                if ((script || link) && Directory.Exists(gamePath))
                    info.WorkingDirectory = gamePath;
            }
            else
            {
                info.UseShellExecute = false;
                string dir = Path.GetDirectoryName(program);
                info.WorkingDirectory = string.IsNullOrEmpty(dir) ? gamePath : dir;
            }

            Debug.WriteLine("Launch program: " + info.FileName);
            Debug.WriteLine("Launch arguments: " + info.Arguments);
            Debug.WriteLine("Launch working directory: " + info.WorkingDirectory);
            if (Statics.IsAdministrator())
                Debug.WriteLine("Launch note: Meldii is running as administrator, so this process starts with the same rights.");

            Process child = Process.Start(info);
            if (child == null)
            {
                Debug.WriteLine("Launch child id: (none)");
                return null;
            }

            try
            {
                Debug.WriteLine("Launch child id: " + child.Id);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Launch child id unavailable: " + ex.Message);
            }
            return child;
        }

        private static string PowerShellWorkingDirectory(string arguments, string gamePath)
        {
            string ps1 = PathFromFileSwitch(arguments);
            string ps1Dir = "";
            if (!string.IsNullOrEmpty(ps1))
            {
                try
                {
                    ps1Dir = Path.GetDirectoryName(ps1) ?? "";
                }
                catch (Exception)
                {
                    ps1Dir = "";
                }
            }

            if (!string.IsNullOrEmpty(ps1Dir) && Directory.Exists(ps1Dir))
                return ps1Dir;
            if (!string.IsNullOrEmpty(gamePath) && Directory.Exists(gamePath))
                return gamePath;
            if (!string.IsNullOrEmpty(ps1Dir))
                return ps1Dir;
            return gamePath ?? "";
        }

        private static string PathFromFileSwitch(string arguments)
        {
            if (string.IsNullOrEmpty(arguments))
                return "";

            int at = arguments.IndexOf("-File", StringComparison.OrdinalIgnoreCase);
            if (at < 0)
                return "";

            string rest = arguments.Substring(at + 5).Trim();
            if (rest.Length == 0)
                return "";
            if (rest[0] == '"')
            {
                int end = rest.IndexOf('"', 1);
                if (end > 1)
                    return rest.Substring(1, end - 1);
                return "";
            }

            int space = rest.IndexOf(' ');
            return space < 0 ? rest : rest.Substring(0, space);
        }

        // Keep Meldii alive long enough for ShellExecute to finish detaching the launcher.
        private static void WaitForLauncherDetach(Process child)
        {
            var watch = Stopwatch.StartNew();
            bool started = false;
            while (watch.ElapsedMilliseconds < 2000)
            {
                if (watch.ElapsedMilliseconds >= 1000 && ChildHasStarted(child))
                {
                    started = true;
                    break;
                }
                Thread.Sleep(100);
            }

            Debug.WriteLine(started
                ? "Launch: child is running; closing Meldii after " + watch.ElapsedMilliseconds + " ms."
                : "Launch: waited " + watch.ElapsedMilliseconds + " ms before closing Meldii.");
        }

        private static bool ChildHasStarted(Process child)
        {
            if (child == null)
                return false;
            try
            {
                child.Refresh();
                return child.Id > 0 && !child.HasExited;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private void Btt_OpenSettings(object sender, RoutedEventArgs e)
        {
            ToggleFlyout(0);
        }

        private void Btt_OpenHelp(object sender, RoutedEventArgs e)
        {
            ToggleFlyout(1);
        }

        private void AddonDeleteFromLibrary(object sender, MouseButtonEventArgs e)
        {
            ViewModel.AddonDeleteFromLibrary();
        }

        private void Btt_OpenAddonLocation(object sender, MouseButtonEventArgs e)
        {
            ViewModel.OpenAddonLocation();
        }

        private void OnFileDragOver(object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        private async void OnFileDrop(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop))
                return;

            string[] docPath = (string[])e.Data.GetData(DataFormats.FileDrop);
            string library = MeldiiSettings.Self.AddonLibaryPath;
            if (string.IsNullOrWhiteSpace(library))
            {
                ShowAlert("Addon library", "Set an addon library folder in Settings first.");
                return;
            }

            Directory.CreateDirectory(library);

            var ready = new List<string>();
            var needsInfo = new List<string>();
            foreach (string file in docPath)
            {
                if (!string.Equals(Path.GetExtension(file), ".zip", StringComparison.OrdinalIgnoreCase))
                    continue;

                string dest = Path.Combine(library, Path.GetFileName(file));
                bool sameFile = string.Equals(Path.GetFullPath(file), Path.GetFullPath(dest), StringComparison.OrdinalIgnoreCase);
                ZipIniState state = MelderInfoDocument.Inspect(file);
                if (state == ZipIniState.Unreadable)
                {
                    ShowAlert("Could not open zip", "Meldii could not read " + Path.GetFileName(file) + ".");
                    continue;
                }
                if (state == ZipIniState.Missing)
                    needsInfo.Add(file);
                else if (!sameFile)
                    ready.Add(file);
            }

            if (ready.Count > 0)
            {
                var controller = await this.ShowProgressAsync("Please wait...", "Copying addons to library");
                var done = new TaskCompletionSource<bool>();
                var worker = new Thread(new ThreadStart(delegate
                {
                    try
                    {
                        foreach (string file in ready)
                        {
                            try
                            {
                                string dest = Path.Combine(library, Path.GetFileName(file));
                                if (File.Exists(dest))
                                    File.Delete(dest);
                                File.Copy(file, dest);
                            }
                            catch (Exception)
                            {
                            }
                        }
                    }
                    finally
                    {
                        done.TrySetResult(true);
                    }
                }));
                worker.IsBackground = true;
                worker.Start();
                await done.Task;
                await controller.CloseAsync();
            }

            foreach (string file in needsInfo)
                await OfferAddonInfoForDrop(file, library);
        }

        private async Task OfferAddonInfoForDrop(string sourceZip, string library)
        {
            string dest = Path.Combine(library, Path.GetFileName(sourceZip));
            bool sameFile = string.Equals(Path.GetFullPath(sourceZip), Path.GetFullPath(dest), StringComparison.OrdinalIgnoreCase);

            bool create = await ShowMessageDialogYesNo(
                "No addon info",
                Path.GetFileName(sourceZip) + " has no melder_info.ini, so it is not in the list yet.\n\nCreate one now? You can fill in the name and where it should install.");
            if (!create)
            {
                if (ViewModel != null)
                    ViewModel.StatusMessage = string.Format("Left {0} unchanged.", Path.GetFileName(sourceZip));
                return;
            }

            var editor = new AddonInfoWindow();
            editor.Owner = this;
            editor.PrepareForLibraryZip(sourceZip, dest, !sameFile);
            editor.ShowDialog();
        }

        private async void Btt_CheckGitHubUpdates(object sender, RoutedEventArgs e)
        {
            if (!MeldiiSettings.Self.CheckGitHubUpdates)
            {
                if (ViewModel != null)
                    ViewModel.StatusMessage = "Turn on Check GitHub for updates in Settings first.";
                return;
            }
            await RunGitHubChecksAsync();
        }

        private int _gitHubChecks;

        private async Task RunGitHubChecksAsync()
        {
            if (MeldiiSettings.Self == null || !MeldiiSettings.Self.CheckGitHubUpdates)
                return;
            if (System.Threading.Interlocked.Exchange(ref _gitHubChecks, 1) == 1)
                return;
            try
            {
                await GithubAddonUpdates.CheckLibraryAsync(ViewModel);
                MeldiiReleaseOffer offer = await GithubAddonUpdates.FindSelfUpdateAsync(ViewModel);
                if (offer != null)
                    await PromptSelfUpdateAsync(offer);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("GitHub check: " + ex);
                if (ViewModel != null)
                    ViewModel.StatusMessage = "Meldii: GitHub check failed.";
            }
            finally
            {
                System.Threading.Interlocked.Exchange(ref _gitHubChecks, 0);
            }
        }

        private async Task PromptSelfUpdateAsync(MeldiiReleaseOffer offer)
        {
            try
            {
                if (ViewModel != null)
                    ViewModel.StatusMessage = "Meldii v" + offer.RemoteVersion + " is available.";

                while (true)
                {
                    var settings = new MetroDialogSettings()
                    {
                        AffirmativeButtonText = "Update",
                        NegativeButtonText = "Not now",
                        FirstAuxiliaryButtonText = "View release notes",
                        ColorScheme = MetroDialogColorScheme.Accented
                    };
                    string message = "Meldii v" + offer.RemoteVersion + " is available (you have v" + offer.LocalVersion + "). Update now?";
                    MessageDialogResult result = await this.ShowMessageAsync(
                        "Meldii update",
                        message,
                        MessageDialogStyle.AffirmativeAndNegativeAndSingleAuxiliary,
                        settings);
                    if (result == MessageDialogResult.FirstAuxiliary)
                    {
                        OpenMeldiiReleasePage(offer.PageUrl);
                        continue;
                    }
                    if (result == MessageDialogResult.Affirmative)
                    {
                        bool ok = await GithubAddonUpdates.ApplySelfUpdateAsync(ViewModel, offer);
                        if (ViewModel == null)
                            return;
                        if (ok)
                            ViewModel.ShowMeldiiRestart(offer.RemoteVersion);
                        else
                            ViewModel.ShowMeldiiAvailable(offer.RemoteVersion, offer.PageUrl);
                        return;
                    }

                    if (ViewModel != null)
                    {
                        ViewModel.ShowMeldiiAvailable(offer.RemoteVersion, offer.PageUrl);
                        ViewModel.StatusMessage = "Meldii v" + offer.RemoteVersion + " is available.";
                    }
                    return;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Meldii update prompt: " + ex);
                if (ViewModel != null)
                {
                    ViewModel.StatusMessage = "Meldii update skipped.";
                    ViewModel.ShowMeldiiAvailable(offer.RemoteVersion, offer.PageUrl);
                }
            }
        }

        private void Btt_OpenMeldiiRelease(object sender, MouseButtonEventArgs e)
        {
            OpenMeldiiReleasePage(ViewModel == null ? "" : ViewModel.MeldiiReleaseUrl);
            e.Handled = true;
        }

        private void Btt_DismissMeldiiNotice(object sender, MouseButtonEventArgs e)
        {
            if (ViewModel != null)
                ViewModel.DismissMeldiiNotice();
            e.Handled = true;
        }

        private void Btt_RestartMeldii(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            try
            {
                string exe = Environment.ProcessPath;
                if (string.IsNullOrEmpty(exe))
                {
                    if (ViewModel != null)
                        ViewModel.StatusMessage = "Meldii: could not restart.";
                    return;
                }
                var info = new ProcessStartInfo();
                info.FileName = exe;
                info.UseShellExecute = true;
                string dir = Path.GetDirectoryName(exe);
                if (!string.IsNullOrEmpty(dir))
                    info.WorkingDirectory = dir;
                Process.Start(info);
                Application.Current.Shutdown();
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Meldii restart: " + ex.Message);
                if (ViewModel != null)
                    ViewModel.StatusMessage = "Meldii: could not restart.";
            }
        }

        private void OpenMeldiiReleasePage(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                url = "https://github.com/MadBuffoon/Meldii/releases/latest";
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
                Debug.WriteLine("Open Meldii release page: " + ex.Message);
                if (ViewModel != null)
                    ViewModel.StatusMessage = "Could not open the Meldii release page.";
            }
        }

        private async void Btt_UpdateAddon(object sender, MouseButtonEventArgs e)
        {
            AddonMetaData addon = null;
            var source = sender as FrameworkElement;
            if (source != null)
                addon = source.DataContext as AddonMetaData;
            if (addon == null && ViewModel != null)
                addon = ViewModel.SelectedAddon;
            if (ViewModel == null || addon == null || !addon.HasGithubUpdate)
                return;
            await GithubAddonUpdates.UpdateAddonAsync(ViewModel, addon);
        }

        private void Btt_UpdateAll(object sender, MouseButtonEventArgs e)
        {
            if (ViewModel == null || !ViewModel.CanUpdateAll)
                return;
            var review = new UpdateReviewWindow(ViewModel);
            review.Owner = this;
            review.ShowDialog();
        }

        private void Btt_OpenReleasePage(object sender, MouseButtonEventArgs e)
        {
            if (ViewModel == null || ViewModel.SelectedAddon == null)
                return;
            GithubAddonUpdates.OpenReleasePage(ViewModel.SelectedAddon);
        }

        private void AddonList_ContextMenuOpening(object sender, System.Windows.Controls.ContextMenuEventArgs e)
        {
            AddonMetaData addon = ViewModel == null ? null : ViewModel.SelectedAddon;
            bool canUpdate = addon != null && addon.HasGithubUpdate && MeldiiSettings.Self.CheckGitHubUpdates;
            if (UpdateMenuItem != null)
            {
                UpdateMenuItem.IsEnabled = canUpdate;
                UpdateMenuItem.Visibility = canUpdate ? Visibility.Visible : Visibility.Collapsed;
            }
            if (UpdateMenuItem != null)
                UpdateMenuItem.Header = canUpdate ? addon.GithubUpdateLabel : "Update from GitHub";
            if (OpenReleaseMenuItem != null)
            {
                OpenReleaseMenuItem.IsEnabled = canUpdate;
                OpenReleaseMenuItem.Visibility = canUpdate ? Visibility.Visible : Visibility.Collapsed;
            }

            bool singleSelection = AddonList == null || AddonList.SelectedItems == null || AddonList.SelectedItems.Count <= 1;
            string githubPage = (addon != null && singleSelection)
                ? GithubPageUrl.Resolve(addon.AddonPage, addon.UpdateURL)
                : null;
            bool canOpenGithub = !string.IsNullOrEmpty(githubPage);
            if (OpenGithubMenuItem != null)
            {
                OpenGithubMenuItem.IsEnabled = canOpenGithub;
                OpenGithubMenuItem.Visibility = canOpenGithub ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void OpenReleaseMenu_Click(object sender, RoutedEventArgs e)
        {
            if (ViewModel == null || ViewModel.SelectedAddon == null)
                return;
            GithubAddonUpdates.OpenReleasePage(ViewModel.SelectedAddon);
        }

        private async void UpdateMenu_Click(object sender, RoutedEventArgs e)
        {
            await UpdateSelectedAddonAsync();
        }

        private void EditAddonMenu_Click(object sender, RoutedEventArgs e)
        {
            Btt_EditAddonInfo(sender, null);
        }

        private void DeleteAddonMenu_Click(object sender, RoutedEventArgs e)
        {
            if (ViewModel != null)
                ViewModel.AddonDeleteFromLibrary();
        }

        private void OpenLocationMenu_Click(object sender, RoutedEventArgs e)
        {
            if (ViewModel != null)
                ViewModel.OpenAddonLocation();
        }

        private void OpenGithubMenu_Click(object sender, RoutedEventArgs e)
        {
            AddonMetaData addon = ViewModel == null ? null : ViewModel.SelectedAddon;
            if (addon == null)
                return;
            if (AddonList != null && AddonList.SelectedItems != null && AddonList.SelectedItems.Count > 1)
                return;

            string url = GithubPageUrl.Resolve(addon.AddonPage, addon.UpdateURL);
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
                Debug.WriteLine("Open GitHub: " + ex.Message);
                if (ViewModel != null)
                    ViewModel.StatusMessage = "Could not open the GitHub page.";
            }
        }

        private async Task UpdateSelectedAddonAsync()
        {
            AddonMetaData addon = ViewModel == null ? null : ViewModel.SelectedAddon;
            if (ViewModel == null || addon == null || !addon.HasGithubUpdate)
                return;
            await GithubAddonUpdates.UpdateAddonAsync(ViewModel, addon);
        }

        private void Btt_CreateAddonInfo(object sender, RoutedEventArgs e)
        {
            var editor = new AddonInfoWindow();
            editor.Owner = this;
            editor.LoadBlank();
            editor.ShowDialog();
        }

        private void Btt_EditAddonInfo(object sender, MouseButtonEventArgs e)
        {
            if (ViewModel == null || ViewModel.SelectedAddon == null || string.IsNullOrEmpty(ViewModel.SelectedAddon.ZipName))
            {
                ShowAlert("Edit addon info", "Select an addon in the list first.");
                return;
            }

            var editor = new AddonInfoWindow();
            editor.Owner = this;
            if (!editor.LoadFromZip(ViewModel.SelectedAddon.ZipName))
            {
                ShowAlert("Edit addon info", "Could not read melder_info.ini from " + Path.GetFileName(ViewModel.SelectedAddon.ZipName) + ".");
                return;
            }
            editor.ShowDialog();
        }

        private void Btt_OpenAddonLibrary_Click(object sender, RoutedEventArgs e)
        {
            string path = MeldiiSettings.Self.AddonLibaryPath;
            if (string.IsNullOrWhiteSpace(path))
                return;

            try
            {
                Directory.CreateDirectory(path);
                var info = new ProcessStartInfo();
                info.FileName = "explorer.exe";
                info.Arguments = "\"" + path + "\"";
                info.UseShellExecute = true;
                if (Statics.IsAdministrator())
                    info.Verb = "runas";
                Process.Start(info);
            }
            catch (Exception)
            {
                ShowAlert("Addon library", "Could not open " + path);
            }
        }

        public static async void ShowAlert(string title, string msg)
        {
            await ShowMessageBox(title, msg);
        }

        public static async Task<bool> ShowMessageDialogYesNo(string title, string message)
        {
            if (Self == null)
                return false;
            return await Self._ShowMessageDialogYesNo(title, message);
        }

        private async Task<bool> _ShowMessageDialogYesNo(string title, string message)
        {
            var mySettings = new MetroDialogSettings()
            {
                AffirmativeButtonText = "Yes",
                NegativeButtonText = "No",
                ColorScheme = MetroDialogColorScheme.Accented
            };
            MessageDialogResult result = await this.ShowMessageAsync(title, message, MessageDialogStyle.AffirmativeAndNegative, mySettings);
            return result == MessageDialogResult.Affirmative;
        }

        public static async Task<bool> ShowMessageBox(string title, string message)
        {
            if (Self == null)
                return false;
            return await Self._ShowMessageBox(title, message);
        }

        private async Task<bool> _ShowMessageBox(string title, string message)
        {
            var mySettings = new MetroDialogSettings()
            {
                AffirmativeButtonText = "Ok",
                ColorScheme = MetroDialogColorScheme.Accented
            };
            MessageDialogResult result = await this.ShowMessageAsync(title, message, MessageDialogStyle.Affirmative, mySettings);
            return result == MessageDialogResult.Affirmative;
        }

        private void AddonList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ViewModel != null)
                ViewModel.OnSelectedAddon(AddonList.SelectedIndex);
        }

        private void ToggleFlyout(int index)
        {
            var items = this.Flyouts.Items;
            for (int i = 0; i < items.Count; i++)
            {
                var flyout = items[i] as Flyout;
                if (flyout == null)
                    continue;

                flyout.IsOpen = i == index && !flyout.IsOpen;
            }
        }

        public static void SetAppTheme(string theme, string accent)
        {
            try
            {
                bool light = string.Equals(theme, "BaseLight", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(theme, "Light", StringComparison.OrdinalIgnoreCase);
                string baseColor = light ? "Light" : "Dark";
                if (string.IsNullOrWhiteSpace(accent))
                    accent = "Purple";

                var mahappsTheme = ThemeManager.Current.GetTheme(baseColor + "." + accent, false);
                if (mahappsTheme == null)
                    mahappsTheme = ThemeManager.Current.GetTheme("Dark.Purple", false);
                if (mahappsTheme != null)
                    ThemeManager.Current.ChangeTheme(Application.Current, mahappsTheme);

                Application.Current.Resources["BlackBrush"] = new SolidColorBrush(light ? Colors.Black : Colors.White);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("SetAppTheme: " + ex.Message);
            }
        }
    }
}
