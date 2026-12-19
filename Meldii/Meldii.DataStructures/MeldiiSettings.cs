using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.Serialization.Json;

namespace Meldii.DataStructures
{
    public class MeldiiSettings
    {
        public static MeldiiSettings Self = new MeldiiSettings();

        public string FirefallInstallPath = "";
        public string AddonLibaryPath = "";
        public bool CloseMeldiiOnFirefallLaunch = true;
        public string Theme;
        public string ThemeAccent;
        public bool LaunchFirefallWithSteam = false;
        public string LaunchCommand = "";
        public string LaunchArguments = "";
        public bool CheckGitHubUpdates = true;
        public bool AutoCloseUpdateReview = false;
        public bool CloseExistingLauncherOnLaunch = false;

        // Left in so settings.json written by older Meldii still loads. Nothing reads these anymore.
        public bool IsMelderProtocolEnabled = false;
        public bool CheckForPatchs = false;

        public void Load()
        {
            try
            {
                if (string.IsNullOrEmpty(Statics.SettingsPath) || !File.Exists(Statics.SettingsPath))
                    return;

                using (FileStream fs = File.Open(Statics.SettingsPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    var serializer = new DataContractJsonSerializer(typeof(MeldiiSettings));
                    var loaded = (MeldiiSettings)serializer.ReadObject(fs);
                    if (loaded != null)
                        Self = loaded;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Error loading settings.json: " + ex.Message);
            }
        }

        public void Save()
        {
            try
            {
                if (string.IsNullOrEmpty(Statics.SettingsPath))
                    return;

                string dir = Path.GetDirectoryName(Statics.SettingsPath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);

                using (FileStream fs = File.Open(Statics.SettingsPath, FileMode.Create, FileAccess.Write, FileShare.Read))
                {
                    var serializer = new DataContractJsonSerializer(typeof(MeldiiSettings));
                    serializer.WriteObject(fs, this);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Error saving settings.json: " + ex.Message);
            }
        }
    }
}
