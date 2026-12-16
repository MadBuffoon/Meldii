using System;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Common.WPF;
using Meldii.AddonProviders;

namespace Meldii.Views
{
    public class MainViewModel : INotifyPropertyChanged
    {
        public SortableObservableCollection<AddonMetaData> LocalAddons { get; set; }

        private string _StatusMessage;
        public string StatusMessage
        {
            get { return _StatusMessage; }
            set { _StatusMessage = value; NotifyPropertyChanged("StatusMessage"); }
        }

        public int SelectedAddonIndex = -1;
        public AddonMetaData _SelectedAddon;
        public AddonMetaData SelectedAddon
        {
            get { return _SelectedAddon; }
            set { _SelectedAddon = value; NotifyPropertyChanged("SelectedAddon"); }
        }

        public SettingsView _SettingsView;
        public SettingsView SettingsView
        {
            get { return _SettingsView; }
            set { _SettingsView = value; NotifyPropertyChanged("SettingsView"); }
        }

        public HelpView _HelpView;
        public HelpView HelpViewa
        {
            get { return _HelpView; }
            set { _HelpView = value; NotifyPropertyChanged("HelpViewa"); }
        }

        public MainViewModel()
        {
            HelpViewa = new HelpView();
            SettingsView = new SettingsView();
            StatusMessage = "Loading addon library...";
            LocalAddons = new SortableObservableCollection<AddonMetaData>();
            LocalAddons.CollectionChanged += LocalAddons_CollectionChanged;
            SettingsView.PropertyChanged += SettingsView_PropertyChanged;
        }

        private bool _MeldiiNoticeVisible;
        private bool _MeldiiReleaseLinkVisible;
        private bool _MeldiiRestartVisible;
        private string _MeldiiNoticeText = "";
        private string _MeldiiReleaseUrl = "";

        public bool MeldiiNoticeVisible
        {
            get { return _MeldiiNoticeVisible; }
        }

        public bool MeldiiReleaseLinkVisible
        {
            get { return _MeldiiReleaseLinkVisible; }
        }

        public bool MeldiiRestartVisible
        {
            get { return _MeldiiRestartVisible; }
        }

        public string MeldiiNoticeText
        {
            get { return _MeldiiNoticeText; }
        }

        public string MeldiiReleaseUrl
        {
            get { return _MeldiiReleaseUrl; }
        }

        public void ShowMeldiiAvailable(string version, string pageUrl)
        {
            _MeldiiReleaseUrl = pageUrl ?? "";
            _MeldiiNoticeText = "Meldii v" + version + " is available";
            _MeldiiRestartVisible = false;
            _MeldiiReleaseLinkVisible = true;
            _MeldiiNoticeVisible = true;
            NotifyMeldiiNotice();
        }

        public void ShowMeldiiRestart(string version)
        {
            _MeldiiNoticeText = "Meldii updated to v" + version + ". Restart to use it.";
            _MeldiiRestartVisible = true;
            _MeldiiReleaseLinkVisible = false;
            _MeldiiNoticeVisible = true;
            NotifyMeldiiNotice();
        }

        public void DismissMeldiiNotice()
        {
            _MeldiiNoticeVisible = false;
            NotifyPropertyChanged("MeldiiNoticeVisible");
        }

        private void NotifyMeldiiNotice()
        {
            NotifyPropertyChanged("MeldiiNoticeText");
            NotifyPropertyChanged("MeldiiNoticeVisible");
            NotifyPropertyChanged("MeldiiReleaseLinkVisible");
            NotifyPropertyChanged("MeldiiRestartVisible");
            NotifyPropertyChanged("MeldiiReleaseUrl");
        }

        public bool CanUpdateAll
        {
            get
            {
                return SettingsView != null
                    && SettingsView.CheckGitHubUpdates
                    && LocalAddons != null
                    && LocalAddons.Any(a => a.HasGithubUpdate);
            }
        }

        private void SettingsView_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == "CheckGitHubUpdates")
                NotifyPropertyChanged("CanUpdateAll");
        }

        private void LocalAddons_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.OldItems != null)
            {
                foreach (AddonMetaData addon in e.OldItems)
                    addon.PropertyChanged -= Addon_PropertyChanged;
            }
            if (e.NewItems != null)
            {
                foreach (AddonMetaData addon in e.NewItems)
                {
                    addon.PropertyChanged -= Addon_PropertyChanged;
                    addon.PropertyChanged += Addon_PropertyChanged;
                }
            }
            if (e.Action == NotifyCollectionChangedAction.Reset && LocalAddons != null)
            {
                foreach (AddonMetaData addon in LocalAddons)
                {
                    addon.PropertyChanged -= Addon_PropertyChanged;
                    addon.PropertyChanged += Addon_PropertyChanged;
                }
            }
            NotifyPropertyChanged("CanUpdateAll");
        }

        private void Addon_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == "HasGithubUpdate")
                NotifyPropertyChanged("CanUpdateAll");
        }

        public void SortAddonList()
        {
            App.Current.Dispatcher.BeginInvoke((Action)delegate
            {
                LocalAddons.Sort(x => x.Name, ListSortDirection.Ascending);
            });
        }

        public void OpenAddonLocation()
        {
            if (SelectedAddonIndex < 0 || SelectedAddonIndex >= LocalAddons.Count || SelectedAddon == null)
                return;

            if (!SelectedAddon.IsAddon && !Statics.IsFirefallInstallValid(DataStructures.MeldiiSettings.Self.FirefallInstallPath))
            {
                MainWindow.ShowAlert("Open location", "Set your Firefall install folder in Settings first.");
                return;
            }

            string dest = SelectedAddon.IsAddon ? Statics.AddonsFolder : Statics.GetPathForMod(SelectedAddon.Destination);
            try
            {
                if (!string.IsNullOrWhiteSpace(dest) && !Directory.Exists(dest))
                    Directory.CreateDirectory(dest);

                Process.Start(new ProcessStartInfo
                {
                    FileName = dest,
                    UseShellExecute = true
                });
            }
            catch (Exception)
            {
                MainWindow.ShowAlert("Open location", "Could not open " + dest);
            }
        }

        public void OnSelectedAddon(int selectedIdx)
        {
            SelectedAddonIndex = selectedIdx;
            if (selectedIdx >= 0 && selectedIdx < LocalAddons.Count)
                SelectedAddon = LocalAddons[selectedIdx];
        }

        public async void AddonDeleteFromLibrary()
        {
            if (SelectedAddonIndex >= 0 && SelectedAddonIndex < LocalAddons.Count)
            {
                if (await MainWindow.ShowMessageDialogYesNo("Are you sure?", string.Format("This will delete {0} Version: {1} from your addon library.", SelectedAddon.Name, SelectedAddon.Version)))
                {
                    AddonManager.Self.DeleteAddonFromLibrary(SelectedAddonIndex);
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
