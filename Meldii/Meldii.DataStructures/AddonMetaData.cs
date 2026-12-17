using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;

namespace Meldii.Views
{
    public class AddonMetaData : INotifyPropertyChanged
    {
        public bool _IsEnabled;
        public bool _IsNotSuported = false;
        public string Name { get; set; }
        public bool IsAddon;
        private string _Version;
        private string _AvailableVersion = "";
        private bool _IsUptoDate;
        public string Author { get; set; }
        public string Description { get; set; }
        public string Destination { get; set; }
        public string AddonPage { get; set; }
        public string Patch { get; set; }
        public string Source { get; set; }
        public List<string> InstalledFilesList;
        public List<string> RemoveFilesList;
        public List<string> IngoreFileList;
        public string ZipName { get; set; }
        public bool IsPendingDelete = false;
        public string DownloadURL = null;
        public string ReleasePageUrl = null;
        public bool _IsUpdating = false;

        private string _UpdateURL;
        public string UpdateURL
        {
            get
            {
                if (string.IsNullOrEmpty(_UpdateURL))
                    return AddonPage;
                return _UpdateURL;
            }
            set { _UpdateURL = value; }
        }

        public string UiVersion
        {
            get
            {
                if (HasGithubUpdate)
                    return string.Format("(v{0} / {1})", Version, AvailableVersion);
                return string.Format("(v{0})", Version);
            }
        }

        public bool HasGithubUpdate
        {
            get { return !_IsUptoDate && !string.IsNullOrEmpty(_AvailableVersion); }
        }

        public string GithubUpdateLabel
        {
            get { return HasGithubUpdate ? "Update to v" + _AvailableVersion : ""; }
        }

        public string UiNameAndVersion
        {
            get { return string.Format("{0} (v{1})", Name, Version); }
        }

        public string UiAuthor
        {
            get { return string.Format("by {0}", Author); }
        }

        public string UiType
        {
            get { return IsAddon ? "Addon" : "Mod"; }
        }

        public string Version
        {
            get { return _Version; }
            set
            {
                _Version = value;
                Update("UiVersion");
                Update("Version");
            }
        }

        public string AvailableVersion
        {
            get { return _AvailableVersion; }
            set
            {
                _AvailableVersion = value;
                Update("UiVersion");
                Update("AvailableVersion");
                Update("HasGithubUpdate");
                Update("GithubUpdateLabel");
            }
        }

        public bool IsUptoDate
        {
            get { return _IsUptoDate && !_IsNotSuported; }
            set
            {
                _IsUptoDate = value;
                Update("IsUptoDate");
                Update("UiVersion");
                Update("HasGithubUpdate");
                Update("GithubUpdateLabel");
            }
        }

        public bool IsEnabled
        {
            get { return _IsEnabled; }
            set
            {
                if (_IsEnabled == value)
                {
                    Update("IsEnabled");
                    return;
                }

                _IsEnabled = value;

                if (Statics.AddonManager != null && !Statics.SuppressAddonActions)
                {
                    bool ok = _IsEnabled
                        ? Statics.AddonManager.InstallAddon(this)
                        : Statics.AddonManager.UninstallAddon(this);
                    if (!ok)
                        _IsEnabled = !_IsEnabled;
                }

                Update("IsEnabled");
            }
        }

        /// <summary>
        /// Updates the checkbox without installing or uninstalling files.
        /// </summary>
        public void SetEnabledState(bool enabled)
        {
            _IsEnabled = enabled;
            Update("IsEnabled");
        }

        public bool IsNotSuported
        {
            get { return _IsNotSuported; }
            set
            {
                _IsNotSuported = value;
                Update("IsNotSuported");
            }
        }

        public bool IsUpdating
        {
            get { return _IsUpdating; }
            set
            {
                _IsUpdating = value;
                Update("IsUpdating");
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        private void Update(string propertyName)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null)
                handler(this, new PropertyChangedEventArgs(propertyName));
        }

        public bool CheckIfAddonOrMod()
        {
            IsAddon = true;

            if (RemoveFilesList != null && RemoveFilesList.Count > 0)
            {
                IsAddon = false;
            }
            else if (!string.IsNullOrEmpty(Destination) && !string.IsNullOrEmpty(ZipName))
            {
                try
                {
                    string dest = Destination;
                    using (ZipArchive zip = ZipFile.OpenRead(ZipName))
                    {
                        foreach (ZipArchiveEntry entry in zip.Entries)
                        {
                            if (string.IsNullOrEmpty(entry.Name))
                                continue;

                            string file = entry.FullName.Replace('\\', '/');
                            string zipFolder = Path.GetFileNameWithoutExtension(ZipName) + "/";
                            string fileName = file.Replace(zipFolder, "");
                            string modFilePath = Path.Combine(Statics.GetPathForMod(dest), fileName.Replace('/', Path.DirectorySeparatorChar));
                            if (File.Exists(modFilePath))
                            {
                                IsAddon = false;
                                return false;
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine("CheckIfAddonOrMod: " + ex.Message);
                }
            }

            return IsAddon;
        }

        public void ReadFromIni(TextReader reader)
        {
            InstalledFilesList = new List<string>();
            RemoveFilesList = new List<string>();
            IngoreFileList = new List<string>();
            IngoreFileList.Add(Statics.MelderInfoFileName);
            bool isMultilineDesc = false;

            while (reader.Peek() != -1)
            {
                string line = reader.ReadLine();
                if (line == null)
                    break;

                int sep = line.IndexOf('=');
                if (sep != -1)
                {
                    string name = line.Substring(0, sep).Trim().ToLower();
                    string value = line.Substring(sep + 1).Trim();
                    isMultilineDesc = false;

                    switch (name)
                    {
                        case "title":
                            Name = value;
                            break;
                        case "author":
                            Author = value;
                            break;
                        case "version":
                            Version = value;
                            break;
                        case "compatible":
                        case "patch":
                            // COMPATIBLE is the older name. PATCH is the one most addons use now.
                            Patch = value;
                            break;
                        case "url":
                            AddonPage = value;
                            Uri uriResult;
                            bool isValidUrl = Uri.TryCreate(AddonPage, UriKind.Absolute, out uriResult)
                                && (uriResult.Scheme == Uri.UriSchemeHttp || uriResult.Scheme == Uri.UriSchemeHttps);
                            if (!isValidUrl)
                                AddonPage = "";
                            break;
                        case "source":
                            Source = value;
                            break;
                        case "desc":
                        case "description":
                            // DESC is the older name. DESCRIPTION is the usual one.
                            isMultilineDesc = true;
                            Description = value;
                            break;
                        case "dest":
                        case "destination":
                            // DEST is the older name. DESTINATION is the usual one. A trailing slash is kept.
                            Destination = value;
                            break;
                        case "providertype":
                            // Old files may say git. That is stored only. Meldii does not contact a server.
                            break;
                        case "updateurl":
                        case "dlurl":
                            // Kept as text. Meldii does not download it.
                            UpdateURL = value;
                            break;
                        case "installed":
                            InstalledFilesList.Add(value);
                            break;
                        case "remove":
                            RemoveFilesList.Add(value);
                            break;
                        case "ignore":
                            IngoreFileList.Add(value);
                            break;
                    }
                }
                else if (isMultilineDesc)
                {
                    Description += "\n" + line;
                }
            }

            if (Destination != null && Statics.FixPathSlashes(Destination).Contains(Statics.DefaultAddonLocation) || Destination == "")
            {
                Destination = null;
                Debug.WriteLine("Fixed dest in addon/mod: " + Name);
            }

            if (Destination != null && Destination.ToLower().StartsWith("addons/"))
                Destination = Destination.Substring(6);
        }

        public void WriteToIni(string path)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            using (TextWriter ini = new StreamWriter(File.Create(path)))
            {
                ini.WriteLine(string.Format("; Meldii generated installation info for {0}.\n", Name));

                ini.WriteLine(string.Format("title={0}", Name));
                ini.WriteLine(string.Format("author={0}", Author));
                ini.WriteLine(string.Format("version={0}", Version));
                ini.WriteLine(string.Format("patch={0}", Patch));
                ini.WriteLine(string.Format("url={0}", AddonPage));
                ini.WriteLine(string.Format("destination={0}", Destination));
                ini.WriteLine(string.Format("description={0}", Description));

                if (!string.IsNullOrEmpty(Source))
                    ini.WriteLine(string.Format("source={0}", Source));

                if (!string.IsNullOrEmpty(_UpdateURL))
                    ini.WriteLine(string.Format("updateurl={0}", _UpdateURL));

                if (InstalledFilesList != null)
                {
                    foreach (string str in InstalledFilesList)
                        ini.WriteLine(string.Format("installed={0}", str));
                }

                if (RemoveFilesList != null)
                {
                    foreach (string str in RemoveFilesList)
                        ini.WriteLine(string.Format("remove={0}", str));
                }

                if (IngoreFileList != null)
                {
                    foreach (string str in IngoreFileList)
                        ini.WriteLine(string.Format("ignore={0}", str));
                }
            }
        }
    }
}
