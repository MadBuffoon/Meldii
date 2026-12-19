using System;
using System.ComponentModel;
using Meldii.AddonProviders;
using Meldii.DataStructures;

namespace Meldii.Views
{
    public enum Themes
    {
        BaseLight,
        BaseDark
    }

    public enum ThemeAccents
    {
        Amber,
        Blue,
        Brown,
        Cobalt,
        Crimson,
        Cyan,
        Emerald,
        Green,
        Indigo,
        Lime,
        Magenta,
        Mauve,
        Olive,
        Orange,
        Pink,
        Purple,
        Red,
        Sienna,
        Steel,
        Taupe,
        Teal,
        Violet,
        Yellow
    }

    public class SettingsView : INotifyPropertyChanged
    {
        private string _FirefallInstall;
        private string _AddonLibaryPath;
        private bool _CloseMeldiiOnFirefallLaunch;
        private string _Theme;
        private string _ThemeAccent;
        private bool _LaunchFirefallWithSteam;
        private string _LaunchCommand;
        private string _LaunchArguments;
        private bool _CheckGitHubUpdates;
        private bool _AutoCloseUpdateReview;
        private bool _CloseExistingLauncherOnLaunch;

        public SettingsView()
        {
            FirefallInstall = MeldiiSettings.Self.FirefallInstallPath ?? "";
            AddonLibaryPath = MeldiiSettings.Self.AddonLibaryPath ?? "";
            CloseMeldiiOnFirefallLaunch = MeldiiSettings.Self.CloseMeldiiOnFirefallLaunch;
            Theme = string.IsNullOrEmpty(MeldiiSettings.Self.Theme) ? "BaseDark" : MeldiiSettings.Self.Theme;
            ThemeAccent = string.IsNullOrEmpty(MeldiiSettings.Self.ThemeAccent) ? "Purple" : MeldiiSettings.Self.ThemeAccent;
            LaunchFirefallWithSteam = MeldiiSettings.Self.LaunchFirefallWithSteam;
            LaunchCommand = MeldiiSettings.Self.LaunchCommand ?? "";
            LaunchArguments = MeldiiSettings.Self.LaunchArguments ?? "";
            _CheckGitHubUpdates = MeldiiSettings.Self.CheckGitHubUpdates;
            _AutoCloseUpdateReview = MeldiiSettings.Self.AutoCloseUpdateReview;
            _CloseExistingLauncherOnLaunch = MeldiiSettings.Self.CloseExistingLauncherOnLaunch;
        }

        public string FirefallInstall
        {
            get { return _FirefallInstall; }
            set
            {
                _FirefallInstall = value;
                NotifyPropertyChanged("FirefallInstall");
            }
        }

        public string AddonLibaryPath
        {
            get { return _AddonLibaryPath; }
            set
            {
                _AddonLibaryPath = value;
                NotifyPropertyChanged("AddonLibaryPath");
            }
        }

        public bool CloseMeldiiOnFirefallLaunch
        {
            get { return _CloseMeldiiOnFirefallLaunch; }
            set
            {
                _CloseMeldiiOnFirefallLaunch = value;
                NotifyPropertyChanged("CloseMeldiiOnFirefallLaunch");
            }
        }

        public string Theme
        {
            get { return _Theme; }
            set
            {
                _Theme = value;
                NotifyPropertyChanged("Theme");

                if (_ThemeAccent != null)
                    MainWindow.SetAppTheme(_Theme, _ThemeAccent);
            }
        }

        public string ThemeAccent
        {
            get { return _ThemeAccent; }
            set
            {
                _ThemeAccent = value;
                NotifyPropertyChanged("ThemeAccent");

                if (_Theme != null)
                    MainWindow.SetAppTheme(_Theme, _ThemeAccent);
            }
        }

        public bool LaunchFirefallWithSteam
        {
            get { return _LaunchFirefallWithSteam; }
            set
            {
                _LaunchFirefallWithSteam = value;
                NotifyPropertyChanged("LaunchFirefallWithSteam");
            }
        }

        public string LaunchCommand
        {
            get { return _LaunchCommand; }
            set
            {
                _LaunchCommand = value;
                NotifyPropertyChanged("LaunchCommand");
            }
        }

        public string LaunchArguments
        {
            get { return _LaunchArguments; }
            set
            {
                _LaunchArguments = value;
                NotifyPropertyChanged("LaunchArguments");
            }
        }

        public bool CheckGitHubUpdates
        {
            get { return _CheckGitHubUpdates; }
            set
            {
                if (_CheckGitHubUpdates == value)
                    return;
                _CheckGitHubUpdates = value;
                NotifyPropertyChanged("CheckGitHubUpdates");
                MeldiiSettings.Self.CheckGitHubUpdates = value;
                MeldiiSettings.Self.Save();
                if (!value && AddonManager.Self != null)
                    AddonManager.Self.ClearGithubUpdateMarkers();
            }
        }

        public bool AutoCloseUpdateReview
        {
            get { return _AutoCloseUpdateReview; }
            set
            {
                if (_AutoCloseUpdateReview == value)
                    return;
                _AutoCloseUpdateReview = value;
                NotifyPropertyChanged("AutoCloseUpdateReview");
            }
        }

        public bool CloseExistingLauncherOnLaunch
        {
            get { return _CloseExistingLauncherOnLaunch; }
            set
            {
                if (_CloseExistingLauncherOnLaunch == value)
                    return;
                _CloseExistingLauncherOnLaunch = value;
                NotifyPropertyChanged("CloseExistingLauncherOnLaunch");
            }
        }

        public void SaveSettings()
        {
            bool hasAddonLibFolderChanged = MeldiiSettings.Self.AddonLibaryPath != _AddonLibaryPath;

            MeldiiSettings.Self.FirefallInstallPath = _FirefallInstall ?? "";
            MeldiiSettings.Self.AddonLibaryPath = _AddonLibaryPath ?? "";
            MeldiiSettings.Self.CloseMeldiiOnFirefallLaunch = _CloseMeldiiOnFirefallLaunch;
            MeldiiSettings.Self.Theme = Theme;
            MeldiiSettings.Self.ThemeAccent = ThemeAccent;
            MeldiiSettings.Self.LaunchFirefallWithSteam = _LaunchFirefallWithSteam;

            string program = _LaunchCommand ?? "";
            string launchArgs = _LaunchArguments ?? "";
            Statics.NormalizeLaunchCommand(ref program, ref launchArgs);
            LaunchCommand = program;
            LaunchArguments = launchArgs;
            MeldiiSettings.Self.LaunchCommand = program;
            MeldiiSettings.Self.LaunchArguments = launchArgs;
            MeldiiSettings.Self.CheckGitHubUpdates = _CheckGitHubUpdates;
            MeldiiSettings.Self.AutoCloseUpdateReview = _AutoCloseUpdateReview;
            MeldiiSettings.Self.CloseExistingLauncherOnLaunch = _CloseExistingLauncherOnLaunch;
            MeldiiSettings.Self.Save();

            if (hasAddonLibFolderChanged && AddonManager.Self != null)
            {
                try
                {
                    AddonManager.Self.GetLocalAddons();
                    AddonManager.Self.GetInstalledAddons();
                    AddonManager.Self.SetupFolderWatchers();
                }
                catch (Exception)
                {
                }
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        private void NotifyPropertyChanged(string propertyName)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null)
                handler(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
