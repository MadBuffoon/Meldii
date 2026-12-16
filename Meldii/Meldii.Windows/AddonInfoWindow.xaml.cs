using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using MahApps.Metro.Controls;
using MahApps.Metro.Controls.Dialogs;
using Meldii.AddonProviders;
using Microsoft.Win32;

namespace Meldii.Windows
{
    public partial class AddonInfoWindow : MetroWindow
    {
        private bool _loading;
        private string _sourceZip;
        private string _libraryZip;
        private bool _providerExplicit;

        public AddonInfoWindow()
        {
            InitializeComponent();
            foreach (string dest in MelderInfoDocument.CommonDestinations)
                DestBox.Items.Add(dest);
            ProviderBox.Items.Add(AddonProviderType.FirefallForums.ToString());
            ProviderBox.Items.Add(AddonProviderType.Git.ToString());
            ProviderBox.Items.Add(AddonProviderType.DirectDownload.ToString());
            DestBox.AddHandler(TextBox.TextChangedEvent, new TextChangedEventHandler(FieldChanged));
            LoadBlank();
        }

        public void LoadBlank()
        {
            _sourceZip = null;
            _libraryZip = null;
            Apply(MelderInfoDocument.Blank());
            SaveLibraryButton.Visibility = Visibility.Collapsed;
        }

        public bool LoadFromZip(string zipPath)
        {
            MelderInfoDocument doc = MelderInfoDocument.ReadFromZip(zipPath);
            if (doc == null)
                return false;
            _sourceZip = null;
            _libraryZip = zipPath;
            Apply(doc);
            SaveLibraryButton.Content = "Save into Addon Zip";
            SaveLibraryButton.Visibility = Visibility.Visible;
            return true;
        }

        public void PrepareForLibraryZip(string sourceZip, string libraryZip, bool copyFromSource)
        {
            MelderInfoDocument doc = MelderInfoDocument.GuessFromZip(string.IsNullOrEmpty(sourceZip) ? libraryZip : sourceZip);
            _sourceZip = copyFromSource ? sourceZip : null;
            _libraryZip = libraryZip;
            Apply(doc);
            SaveLibraryButton.Content = copyFromSource ? "Save and Add to Library" : "Save into Addon Zip";
            SaveLibraryButton.Visibility = Visibility.Visible;
        }

        private void Apply(MelderInfoDocument doc)
        {
            _loading = true;
            TitleBox.Text = doc.Title ?? "";
            AuthorBox.Text = doc.Author ?? "";
            VersionBox.Text = string.IsNullOrWhiteSpace(doc.Version) ? "1.0" : doc.Version;
            CompatibleBox.Text = doc.Compatible ?? "";
            UrlBox.Text = doc.Url ?? "";
            DestBox.Text = string.IsNullOrWhiteSpace(doc.Dest) ? MelderInfoDocument.DefaultDest : doc.Dest;
            DescBox.Text = doc.Description ?? "";
            SourceBox.Text = doc.Source ?? "";
            UpdateUrlBox.Text = doc.UpdateUrl ?? "";
            _providerExplicit = doc.ProviderTypeExplicit;
            ProviderBox.Text = string.IsNullOrWhiteSpace(doc.ProviderType)
                ? AddonProviderType.FirefallForums.ToString()
                : doc.ProviderType;
            RemoveBox.Text = JoinLines(doc.Remove);
            IgnoreBox.Text = JoinLines(doc.Ignore);
            InstalledBox.Text = JoinLines(doc.Installed);
            _loading = false;
            RefreshPreview();
        }

        private MelderInfoDocument Collect()
        {
            var doc = new MelderInfoDocument();
            doc.Title = TitleBox.Text;
            doc.Author = AuthorBox.Text;
            doc.Version = string.IsNullOrWhiteSpace(VersionBox.Text) ? "1.0" : VersionBox.Text;
            doc.Compatible = CompatibleBox.Text;
            doc.Url = UrlBox.Text;
            doc.Dest = DestBox.Text;
            doc.Description = DescBox.Text;
            doc.Source = SourceBox.Text;
            doc.UpdateUrl = UpdateUrlBox.Text;
            doc.ProviderType = ProviderBox.Text;
            doc.ProviderTypeExplicit = _providerExplicit;
            doc.Remove = SplitLines(RemoveBox.Text);
            doc.Ignore = SplitLines(IgnoreBox.Text);
            doc.Installed = SplitLines(InstalledBox.Text);
            return doc;
        }

        private void RefreshPreview()
        {
            if (_loading)
                return;
            PreviewBox.Text = Collect().ToIniText();
        }

        private void FieldChanged(object sender, RoutedEventArgs e)
        {
            if (_loading)
                return;
            if (ReferenceEquals(sender, ProviderBox))
                _providerExplicit = true;
            RefreshPreview();
        }

        private async void SaveLibrary_Click(object sender, RoutedEventArgs e)
        {
            if (!await ValidateAsync())
                return;
            if (string.IsNullOrWhiteSpace(_libraryZip))
                return;

            try
            {
                string ini = Collect().ToIniText();
                AddonManager.Self.WithoutWatcher(delegate
                {
                    if (string.IsNullOrEmpty(_sourceZip))
                        MelderInfoDocument.WriteIniIntoZip(_libraryZip, ini);
                    else
                        MelderInfoDocument.CopyZipAndWriteIni(_sourceZip, _libraryZip, ini);
                });
                AddonManager.Self.ReloadZip(_libraryZip);
                DialogResult = true;
            }
            catch (Exception ex)
            {
                await this.ShowMessageAsync("Could not save", "The zip could not be updated.\n" + ex.Message);
            }
        }

        private async void SaveFile_Click(object sender, RoutedEventArgs e)
        {
            if (!await ValidateAsync())
                return;

            var dialog = new SaveFileDialog();
            dialog.Filter = "Addon info (*.ini)|*.ini";
            dialog.FileName = "melder_info.ini";
            dialog.Title = "Save addon info";
            if (dialog.ShowDialog(this) != true)
                return;

            try
            {
                File.WriteAllText(dialog.FileName, Collect().ToIniText());
            }
            catch (Exception ex)
            {
                await this.ShowMessageAsync("Could not save", ex.Message);
            }
        }

        private async void AddToZip_Click(object sender, RoutedEventArgs e)
        {
            if (!await ValidateAsync())
                return;

            var dialog = new OpenFileDialog();
            dialog.Filter = "Addon zip (*.zip)|*.zip";
            dialog.Title = "Choose the zip to put melder_info.ini into";
            if (dialog.ShowDialog(this) != true)
                return;

            string picked = dialog.FileName;
            if (!string.IsNullOrEmpty(_sourceZip)
                && string.Equals(Path.GetFullPath(picked), Path.GetFullPath(_sourceZip), StringComparison.OrdinalIgnoreCase))
            {
                await this.ShowMessageAsync("Original zip left alone", "That zip is the one you dropped. Use Save and Add to Library. Meldii will copy it into the library and will not change the original.");
                return;
            }

            try
            {
                string ini = Collect().ToIniText();
                MelderInfoDocument.WriteIniIntoZip(picked, ini);
                if (IsInLibrary(picked) && AddonManager.Self != null)
                    AddonManager.Self.ReloadZip(picked);
                await this.ShowMessageAsync("Addon info added", "melder_info.ini was written into " + Path.GetFileName(picked) + ".");
            }
            catch (Exception ex)
            {
                await this.ShowMessageAsync("Could not update the zip", ex.Message);
            }
        }

        private async void Copy_Click(object sender, RoutedEventArgs e)
        {
            if (!await ValidateAsync())
                return;
            try
            {
                Clipboard.SetText(Collect().ToIniText());
            }
            catch (Exception ex)
            {
                await this.ShowMessageAsync("Could not copy", ex.Message);
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }

        private async Task<bool> ValidateAsync()
        {
            if (string.IsNullOrWhiteSpace(TitleBox.Text))
            {
                await this.ShowMessageAsync("Title needed", "Please enter a title. This is the name shown in the addon list.");
                TitleBox.Focus();
                return false;
            }
            if (string.IsNullOrWhiteSpace(DestBox.Text))
            {
                await this.ShowMessageAsync("Destination needed", "Please enter a destination. For a normal addon, use gui/components/MainUI/Addons. That installs under Documents\\Firefall\\Addons.");
                DestBox.Focus();
                return false;
            }
            return true;
        }

        private static bool IsInLibrary(string zipPath)
        {
            string library = Meldii.DataStructures.MeldiiSettings.Self.AddonLibaryPath;
            if (string.IsNullOrWhiteSpace(library))
                return false;
            string zipFull = Path.GetFullPath(zipPath);
            string libFull = Path.GetFullPath(library);
            if (!libFull.EndsWith(Path.DirectorySeparatorChar.ToString()))
                libFull += Path.DirectorySeparatorChar;
            return zipFull.StartsWith(libFull, StringComparison.OrdinalIgnoreCase);
        }

        private static string JoinLines(System.Collections.Generic.List<string> lines)
        {
            if (lines == null || lines.Count == 0)
                return "";
            return string.Join(Environment.NewLine, lines.ToArray());
        }

        private static System.Collections.Generic.List<string> SplitLines(string text)
        {
            var list = new System.Collections.Generic.List<string>();
            if (string.IsNullOrEmpty(text))
                return list;
            string[] parts = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            foreach (string part in parts)
            {
                if (!string.IsNullOrWhiteSpace(part))
                    list.Add(part.Trim());
            }
            return list;
        }
    }
}
