using System.IO;
using System.Windows;
using Meldii.Views;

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

        private void UserControl_DataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            View = DataContext as SettingsView;
        }
    }
}
