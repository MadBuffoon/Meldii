using System;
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
            Dispatcher.BeginInvoke(new Action(() => Statics.SuppressAddonActions = false), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }

        private void Btt_LaunchFirefall(object sender, RoutedEventArgs e)
        {
            LaunchFirefallProcess("FirefallClient.exe");
        }

        public static void LaunchFirefallProcess(string process)
        {
            string install = MeldiiSettings.Self.FirefallInstallPath ?? "";
            string p = Path.Combine(install, "system", "bin");

            var info = new ProcessStartInfo();
            info.FileName = Path.Combine(p, process);
            info.WorkingDirectory = p;
            info.UseShellExecute = false;

            try
            {
                if (MeldiiSettings.Self.LaunchFirefallWithSteam)
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "steam://run/227700",
                        UseShellExecute = true
                    });
                }
                else
                {
                    Process.Start(info);
                }

                if (MeldiiSettings.Self.CloseMeldiiOnFirefallLaunch)
                    Application.Current.Shutdown();
            }
            catch (System.ComponentModel.Win32Exception)
            {
                ShowAlert("Launch error", "Error launching application.\nCould not find " + process + ".\n\nSearch location: " + p);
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
            var controller = await this.ShowProgressAsync("Please wait...", "Copying addons to library");

            var worker = new Thread(new ThreadStart(delegate
            {
                try
                {
                    string library = MeldiiSettings.Self.AddonLibaryPath;
                    if (string.IsNullOrWhiteSpace(library))
                        return;

                    Directory.CreateDirectory(library);

                    foreach (string file in docPath)
                    {
                        try
                        {
                            if (!string.Equals(Path.GetExtension(file), ".zip", StringComparison.OrdinalIgnoreCase))
                                continue;

                            string dest = Path.Combine(library, Path.GetFileName(file));
                            if (string.Equals(Path.GetFullPath(file), Path.GetFullPath(dest), StringComparison.OrdinalIgnoreCase))
                                continue;

                            if (File.Exists(dest))
                                File.Delete(dest);
                            File.Copy(file, dest);
                        }
                        catch (Exception)
                        {
                        }
                    }
                }
                catch (Exception)
                {
                }
                finally
                {
                    Dispatcher.Invoke(() => controller.CloseAsync());
                }
            }));

            worker.IsBackground = true;
            worker.Start();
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
