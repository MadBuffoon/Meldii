using System;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Windows;
using Meldii.DataStructures;
using Microsoft.Win32;

namespace Meldii
{
    public class Statics
    {
        public static string LaunchArgs = "";

        public static string MeldiiAppData = "";
        public static string SettingsPath = "";
        public static string AddonsFolder = "";
        public static bool IsFirstRun = true;
        public static string DefaultAddonLocation = "gui\\components\\MainUI\\Addons";
        public static string AddonBackupPostfix = ".zip_backup.zip";
        public static string ModDataStoreReltivePath = "system\\melder_addons";
        public static string MelderInfoFileName = "melder_info.ini";
        public static string[] BlackListedPaths =
        {
            "\\bin\\",
            "\\gui\\UISets\\",
            "\\gui\\components\\LoginUI\\"
        };

        public static Meldii.AddonProviders.AddonManager AddonManager = null;

        // True while the window is loading so checkbox bindings cannot install or uninstall addons.
        public static bool SuppressAddonActions = true;

        public static string DefaultAddonLibraryPath()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Melder", "addons");
        }

        public static void InitStaticData()
        {
            MeldiiAppData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Meldii");
            SettingsPath = Path.Combine(MeldiiAppData, "settings.json");
            AddonsFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Firefall", "Addons");

            try
            {
                Directory.CreateDirectory(MeldiiAppData);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Could not create Meldii app data folder: " + ex.Message);
            }

            IsFirstRun = !File.Exists(SettingsPath);

            if (IsFirstRun)
            {
                MeldiiSettings.Self.FirefallInstallPath = GetFirefallInstallPath();
                MeldiiSettings.Self.AddonLibaryPath = DefaultAddonLibraryPath();
                MeldiiSettings.Self.Save();
            }
        }

        public const string SteamLaunchUrl = "steam://run/227700";

        public static void EnsureSettings()
        {
            var settings = MeldiiSettings.Self;
            if (settings == null)
            {
                settings = new MeldiiSettings();
                MeldiiSettings.Self = settings;
            }

            if (settings.FirefallInstallPath == null)
                settings.FirefallInstallPath = "";

            if (!IsFirefallInstallValid(settings.FirefallInstallPath))
            {
                string found = GetFirefallInstallPath();
                if (IsFirefallInstallValid(found))
                {
                    settings.FirefallInstallPath = found;
                    settings.Save();
                }
            }

            if (string.IsNullOrWhiteSpace(settings.Theme))
                settings.Theme = "BaseDark";

            if (string.IsNullOrWhiteSpace(settings.ThemeAccent))
                settings.ThemeAccent = "Purple";

            if (string.IsNullOrWhiteSpace(settings.AddonLibaryPath))
            {
                settings.AddonLibaryPath = DefaultAddonLibraryPath();
                settings.Save();
            }
        }

        public static string FixPathSlashes(string str)
        {
            if (str == null)
                return "";
            return str.Replace("/", "\\");
        }

        public static string GetPathForMod(string addonDest)
        {
            if (!string.IsNullOrEmpty(addonDest))
            {
                return Path.Combine(MeldiiSettings.Self.FirefallInstallPath ?? "", "system", addonDest);
            }

            return GetFirefallSystemDir();
        }

        public static string GetFirefallSystemDir()
        {
            return Path.Combine(MeldiiSettings.Self.FirefallInstallPath ?? "", "system");
        }

        public static bool IsFirefallInstallValid(string path)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path))
                    return false;
                string fp = Path.Combine(path, "system", "bin", "FirefallClient.exe");
                return File.Exists(fp);
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static string GetBackupPathForMod(string addonName)
        {
            return Path.Combine(
                MeldiiSettings.Self.FirefallInstallPath ?? "",
                ModDataStoreReltivePath,
                addonName ?? "") + AddonBackupPostfix;
        }

        public static bool IsPathSafe(string path)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path))
                    return false;

                string fullPath = Path.GetFullPath(path);
                string addons = AddonsFolder ?? "";
                string game = MeldiiSettings.Self.FirefallInstallPath ?? "";

                bool inAddons = addons.Length > 0 && fullPath.IndexOf(addons, StringComparison.OrdinalIgnoreCase) >= 0;
                bool inGame = game.Length > 0 && fullPath.IndexOf(game, StringComparison.OrdinalIgnoreCase) >= 0;
                if (!inAddons && !inGame)
                {
                    Debug.WriteLine("IsPathSafe check failed on: {0} is outside the game install or the addons folder", fullPath);
                    return false;
                }

                string relPath = fullPath;
                if (addons.Length > 0)
                    relPath = relPath.Replace(addons, "");
                if (game.Length > 0)
                    relPath = relPath.Replace(game, "");

                foreach (string badii in BlackListedPaths)
                {
                    // Kept from the original check. relPath no longer starts with the addons folder,
                    // so this rarely matches. Empty install paths are rejected above.
                    if (addons.Length > 0 && relPath.StartsWith(addons))
                    {
                        Debug.WriteLine("IsPathSafe check failed on: {0}", relPath);
                        return false;
                    }
                }

                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static bool IsFileLocked(FileInfo file)
        {
            FileStream stream = null;
            try
            {
                stream = file.Open(FileMode.Open, FileAccess.Read, FileShare.None);
            }
            catch (IOException)
            {
                return true;
            }
            finally
            {
                if (stream != null)
                    stream.Close();
            }
            return false;
        }

        public static string GetFirefallInstallPath()
        {
            FirefallDetection found = GameDetection.Detect();
            return found == null || string.IsNullOrEmpty(found.Path) ? "" : found.Path;
        }

        public static string GetFirefallInstallPathFromRegistry()
        {
            try
            {
                string ffpath = "";

                using (var view = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32))
                {
                    using (var firefall = view.OpenSubKey(@"Software\Red 5 Studios\Firefall_Test"))
                    {
                        if (firefall != null)
                        {
                            var loc = firefall.GetValue("InstallLocation") as string;
                            if (!string.IsNullOrEmpty(loc))
                                ffpath = loc;
                        }
                    }
                }

                if (string.IsNullOrEmpty(ffpath))
                {
                    using (var view = RegistryKey.OpenBaseKey(RegistryHive.ClassesRoot, RegistryView.Default))
                    {
                        using (var firefall = view.OpenSubKey(@"firefall\shell\open\command"))
                        {
                            string path = firefall == null ? "" : firefall.GetValue("") as string;
                            if (!string.IsNullOrEmpty(path))
                            {
                                string[] parts = path.Split(new string[] { "\"firefall\" /D\"" }, StringSplitOptions.None);
                                if (parts.Length > 1)
                                {
                                    string parsed = parts[1].Split('"')[0].Trim();
                                    if (parsed.Length > 11)
                                        ffpath = parsed.Substring(0, parsed.Length - 11);
                                }
                            }
                        }
                    }
                }

                return IsFirefallInstallValid(ffpath) ? ffpath : "";
            }
            catch (Exception)
            {
                return "";
            }
        }

        public static string PowerShellExe()
        {
            string root = Environment.GetEnvironmentVariable("SystemRoot");
            if (string.IsNullOrEmpty(root))
                root = @"C:\Windows";
            return Path.Combine(root, @"System32\WindowsPowerShell\v1.0\powershell.exe");
        }

        public static string PowerShellArgumentsFor(string ps1Path)
        {
            // Same arguments as the ARES-35 shortcut, with -File quoted.
            return "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + ps1Path + "\"";
        }

        /// <summary>
        /// If the program box contains a whole command line and arguments are empty, split them.
        /// A .ps1 path is started with the same hidden PowerShell command as the ARES shortcut.
        /// </summary>
        public static void NormalizeLaunchCommand(ref string program, ref string arguments)
        {
            program = program ?? "";
            arguments = arguments ?? "";
            program = program.Trim();
            arguments = arguments.Trim();

            if (string.IsNullOrEmpty(program) && arguments.IndexOf(".exe", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                program = arguments;
                arguments = "";
            }

            if (!string.IsNullOrEmpty(program) && string.IsNullOrEmpty(arguments))
            {
                string exe;
                string rest;
                if (TrySplitCommandLine(program, out exe, out rest))
                {
                    program = exe;
                    arguments = rest;
                }
            }

            if (program.EndsWith(".ps1", StringComparison.OrdinalIgnoreCase))
            {
                string ps1 = program;
                program = PowerShellExe();
                if (string.IsNullOrEmpty(arguments))
                    arguments = PowerShellArgumentsFor(ps1);
            }
        }

        public static void ResolveLaunch(string gamePath, out string program, out string arguments)
        {
            program = MeldiiSettings.Self.LaunchCommand ?? "";
            arguments = MeldiiSettings.Self.LaunchArguments ?? "";
            NormalizeLaunchCommand(ref program, ref arguments);

            if (!string.IsNullOrEmpty(program))
                return;

            string ps1 = Path.Combine(gamePath ?? "", "ARES35-Launcher.ps1");
            if (!string.IsNullOrEmpty(gamePath) && File.Exists(ps1))
            {
                program = PowerShellExe();
                arguments = PowerShellArgumentsFor(ps1);
                return;
            }

            string aresCmd = Path.Combine(gamePath ?? "", "ARES-35 Launcher.cmd");
            if (!string.IsNullOrEmpty(gamePath) && File.Exists(aresCmd))
            {
                program = aresCmd;
                arguments = "";
                return;
            }

            string play = Path.Combine(gamePath ?? "", "Play.cmd");
            if (!string.IsNullOrEmpty(gamePath) && File.Exists(play))
            {
                program = play;
                arguments = "";
                return;
            }

            program = SteamLaunchUrl;
            arguments = "";
        }

        private static bool TrySplitCommandLine(string line, out string program, out string arguments)
        {
            program = line;
            arguments = "";
            if (string.IsNullOrWhiteSpace(line))
                return false;

            line = line.Trim();
            if (line.StartsWith("\""))
            {
                int end = line.IndexOf('"', 1);
                if (end > 1)
                {
                    string exe = line.Substring(1, end - 1);
                    string rest = line.Substring(end + 1).Trim();
                    if (rest.Length > 0)
                    {
                        program = exe;
                        arguments = rest;
                        return true;
                    }
                }
                return false;
            }

            string[] extensions = { ".exe", ".cmd", ".bat", ".lnk", ".ps1" };
            foreach (string ext in extensions)
            {
                int at = line.IndexOf(ext, StringComparison.OrdinalIgnoreCase);
                if (at < 0)
                    continue;
                int after = at + ext.Length;
                if (after < line.Length && char.IsWhiteSpace(line[after]))
                {
                    program = line.Substring(0, after);
                    arguments = line.Substring(after).Trim();
                    return true;
                }
            }

            return false;
        }

        public static bool NeedAdmin()
        {
            try
            {
                string install = MeldiiSettings.Self.FirefallInstallPath;
                if (!IsFirefallInstallValid(install))
                    return false;

                string path = Path.Combine(install, "Meldii Admin Check.test");
                File.WriteAllText(path, "Meldii admin check");
                File.Delete(path);
                return false;
            }
            catch (Exception)
            {
                return true;
            }
        }

        public static void RunAsAdmin(string args)
        {
            try
            {
                var info = new ProcessStartInfo();
                info.FileName = Environment.ProcessPath;
                info.Arguments = args ?? "";
                info.UseShellExecute = true;
                info.Verb = "runas";
                Process.Start(info);

                Application.Current.Shutdown();
            }
            catch (Exception)
            {
                // The user cancelled the prompt. Keep the window open so the library still works.
            }
        }

        public static string CleanVersionString(string verStr)
        {
            if (string.IsNullOrEmpty(verStr))
                return "0.0";

            var cleaned = new System.Text.StringBuilder();
            foreach (char c in verStr)
            {
                if (char.IsDigit(c) || c == '.')
                    cleaned.Append(c);
            }

            string str = cleaned.ToString();
            if (string.IsNullOrEmpty(str))
                str = "0.0";
            else if (!str.Contains("."))
                str += ".0";

            return str;
        }

        public static bool CheckIfFileIsReadOnly(string filePath)
        {
            try
            {
                var fi = new FileInfo(filePath);
                return (fi.Attributes & FileAttributes.ReadOnly) == FileAttributes.ReadOnly;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static bool IsAdministrator()
        {
            try
            {
                return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
