using System;
using System.IO;
using System.Windows;
using Meldii.Views;
using Microsoft.Win32;

namespace Meldii.Windows
{
    public partial class SettingsFlyout : System.Windows.Controls.UserControl
    {
        private SettingsView View = null;

        public SettingsFlyout()
        {
            InitializeComponent();
        }

        private void Btt_SaveSettings(object sender, RoutedEventArgs e)
        {
            if (View != null)
                View.SaveSettings();
        }

        private void Btt_FirefallPathFind(object sender, RoutedEventArgs e)
        {
            if (View == null)
                return;

            var dialog = new Microsoft.Win32.OpenFolderDialog();
            dialog.Title = "Select your Firefall install folder";
            if (!string.IsNullOrWhiteSpace(View.FirefallInstall) && Directory.Exists(View.FirefallInstall))
                dialog.InitialDirectory = View.FirefallInstall;

            if (dialog.ShowDialog() == true)
                View.FirefallInstall = dialog.FolderName;
        }

        private void Btt_AddonLibFind(object sender, RoutedEventArgs e)
        {
            if (View == null)
                return;

            var dialog = new Microsoft.Win32.OpenFolderDialog();
            dialog.Title = "Select the addon library folder";
            if (!string.IsNullOrWhiteSpace(View.AddonLibaryPath) && Directory.Exists(View.AddonLibaryPath))
                dialog.InitialDirectory = View.AddonLibaryPath;

            if (dialog.ShowDialog() == true)
                View.AddonLibaryPath = dialog.FolderName;
        }

        private void Btt_FirefallAutoDetect(object sender, RoutedEventArgs e)
        {
            if (View == null)
                return;

            FirefallDetection found = GameDetection.Detect();
            if (found != null && Statics.IsFirefallInstallValid(found.Path))
            {
                View.FirefallInstall = found.Path;
                MainWindow.ShowAlert("Firefall found", found.Detail + "\n\nClick Save Settings to keep it.");
            }
            else
            {
                MainWindow.ShowAlert("Firefall not found", "Nothing was found in the registry, Desktop or Start Menu shortcuts, or the usual ARES folders. Use Find to pick the folder.");
            }
        }

        private void Btt_LaunchCommandBrowse(object sender, RoutedEventArgs e)
        {
            if (View == null)
                return;

            var dialog = new OpenFileDialog();
            dialog.Title = "Select the program that starts Firefall";
            dialog.Filter = "Launch files (*.exe;*.cmd;*.bat;*.lnk;*.ps1)|*.exe;*.cmd;*.bat;*.lnk;*.ps1|All files (*.*)|*.*";
            string start = View.LaunchCommand;
            if (!string.IsNullOrWhiteSpace(start))
            {
                string dir = Path.GetDirectoryName(start.Trim().Trim('"'));
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                    dialog.InitialDirectory = dir;
            }
            else if (!string.IsNullOrWhiteSpace(View.FirefallInstall) && Directory.Exists(View.FirefallInstall))
            {
                dialog.InitialDirectory = View.FirefallInstall;
            }

            if (dialog.ShowDialog() != true)
                return;

            if (dialog.FileName.EndsWith(".ps1", StringComparison.OrdinalIgnoreCase))
            {
                View.LaunchCommand = Statics.PowerShellExe();
                View.LaunchArguments = Statics.PowerShellArgumentsFor(dialog.FileName);
            }
            else
            {
                View.LaunchCommand = dialog.FileName;
            }
        }

        private void UserControl_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            View = DataContext as SettingsView;
        }
    }
}
