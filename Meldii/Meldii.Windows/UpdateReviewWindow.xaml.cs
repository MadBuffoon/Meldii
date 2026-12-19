using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using MahApps.Metro.Controls;
using Meldii.DataStructures;
using Meldii.Views;

namespace Meldii.Windows
{
    public partial class UpdateReviewWindow : MetroWindow, INotifyPropertyChanged
    {
        private readonly MainViewModel _view;
        private bool _busy;
        private bool _stop;
        private bool _closed;
        private int _secondsLeft;
        private DispatcherTimer _closeTimer;

        public ObservableCollection<UpdateRow> Rows { get; private set; }
        public string Progress { get; private set; }

        public UpdateReviewWindow(MainViewModel view)
        {
            _view = view;
            Rows = new ObservableCollection<UpdateRow>();
            foreach (AddonMetaData addon in view.LocalAddons.Where(a => a.HasGithubUpdate).ToArray())
            {
                Rows.Add(new UpdateRow
                {
                    Addon = addon,
                    Name = addon.Name,
                    Versions = addon.Version + " -> " + addon.AvailableVersion,
                    Include = true,
                    CanChange = true,
                    RowStatus = ""
                });
            }
            Progress = Rows.Count + " update(s) ready.";
            InitializeComponent();
            DataContext = this;
            Closed += ReviewWindow_Closed;
        }

        private void ReviewWindow_Closed(object sender, EventArgs e)
        {
            _closed = true;
            StopCloseTimer();
        }

        private async void UpdateSelected_Click(object sender, RoutedEventArgs e)
        {
            if (_busy)
                return;
            UpdateRow[] chosen = Rows.Where(r => r.Include).ToArray();
            if (chosen.Length == 0)
            {
                SetProgress("Check at least one addon, or click Cancel.");
                return;
            }

            _busy = true;
            _stop = false;
            CancelButton.Content = "Cancel";
            UpdateButton.IsEnabled = false;
            foreach (UpdateRow row in Rows)
                row.CanChange = false;

            int done = 0;
            int failed = 0;
            foreach (UpdateRow row in chosen)
            {
                if (_stop)
                    break;
                row.RowStatus = "Updating...";
                SetProgress("Updating " + row.Name + " (" + (done + failed + 1) + " of " + chosen.Length + ")...");
                bool ok = await GithubAddonUpdates.UpdateAddonAsync(_view, row.Addon);
                if (ok)
                {
                    done++;
                    row.RowStatus = "Updated";
                }
                else
                {
                    failed++;
                    row.RowStatus = string.IsNullOrEmpty(_view.StatusMessage) ? "Failed" : _view.StatusMessage;
                }
            }

            _busy = false;
            if (!_stop && failed == 0 && done == chosen.Length)
            {
                if (_view != null)
                    _view.StatusMessage = "All updates done.";
                if (MeldiiSettings.Self != null && MeldiiSettings.Self.AutoCloseUpdateReview)
                {
                    StartCloseCountdown();
                    return;
                }

                SetProgress("All updates done.");
                CancelButton.Content = "Close";
                return;
            }

            string summary = done + " updated";
            if (failed > 0)
                summary += ", " + failed + " failed";
            if (_stop)
                summary += ". Stopped before the rest.";
            else
                summary += ".";
            SetProgress(summary);
            CancelButton.Content = "Close";
            if (_view != null)
                _view.StatusMessage = summary;
        }

        private void StartCloseCountdown()
        {
            StopCloseTimer();
            _secondsLeft = 3;
            SetProgress("All updates done. Closing in " + _secondsLeft + "...");
            _closeTimer = new DispatcherTimer();
            _closeTimer.Interval = TimeSpan.FromSeconds(1);
            _closeTimer.Tick += CloseTimer_Tick;
            _closeTimer.Start();
        }

        private void CloseTimer_Tick(object sender, EventArgs e)
        {
            if (_closed)
            {
                StopCloseTimer();
                return;
            }

            _secondsLeft--;
            if (_secondsLeft <= 0)
            {
                StopCloseTimer();
                try
                {
                    Close();
                }
                catch (Exception)
                {
                }
                return;
            }

            SetProgress("All updates done. Closing in " + _secondsLeft + "...");
        }

        private void StopCloseTimer()
        {
            if (_closeTimer == null)
                return;
            _closeTimer.Stop();
            _closeTimer.Tick -= CloseTimer_Tick;
            _closeTimer = null;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            if (_busy)
            {
                _stop = true;
                SetProgress("Stopping after the current addon...");
                return;
            }
            Close();
        }

        private void OpenRelease_Click(object sender, MouseButtonEventArgs e)
        {
            var row = ((FrameworkElement)sender).DataContext as UpdateRow;
            if (row != null)
                GithubAddonUpdates.OpenReleasePage(row.Addon);
            e.Handled = true;
        }

        private void SetProgress(string text)
        {
            Progress = text;
            if (PropertyChanged != null)
                PropertyChanged(this, new PropertyChangedEventArgs("Progress"));
        }

        public event PropertyChangedEventHandler PropertyChanged;
    }

    public class UpdateRow : INotifyPropertyChanged
    {
        public AddonMetaData Addon;
        public string Name { get; set; }
        public string Versions { get; set; }
        private bool _include;
        private bool _canChange;
        private string _rowStatus;

        public bool Include
        {
            get { return _include; }
            set { _include = value; Notify("Include"); }
        }

        public bool CanChange
        {
            get { return _canChange; }
            set { _canChange = value; Notify("CanChange"); }
        }

        public string RowStatus
        {
            get { return _rowStatus; }
            set { _rowStatus = value; Notify("RowStatus"); }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        private void Notify(string name)
        {
            if (PropertyChanged != null)
                PropertyChanged(this, new PropertyChangedEventArgs(name));
        }
    }
}
