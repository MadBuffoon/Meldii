using System;
using System.Collections.Generic;
using System.IO;

namespace Meldii
{
    public class FirefallDetection
    {
        public string Path;
        public string Detail;
    }

    /// <summary>
    /// Finds a local Firefall or ARES-35 folder. Nothing here uses the network.
    /// </summary>
    public static class GameDetection
    {
        private static readonly string[] FolderNames = { "ARES35-Test", "ARES35", "ARES-35" };

        public static FirefallDetection Detect()
        {
            string registry = Statics.GetFirefallInstallPathFromRegistry();
            if (Statics.IsFirefallInstallValid(registry))
            {
                return new FirefallDetection
                {
                    Path = registry,
                    Detail = "Found in the Windows registry."
                };
            }

            FirefallDetection shortcut = FromShortcuts();
            if (shortcut != null)
                return shortcut;

            string folder = FromKnownFolders();
            if (!string.IsNullOrEmpty(folder))
            {
                return new FirefallDetection
                {
                    Path = folder,
                    Detail = "Found " + folder + " (it contains system\\bin\\FirefallClient.exe)."
                };
            }

            return null;
        }

        private static FirefallDetection FromShortcuts()
        {
            FirefallDetection clientHit = null;
            foreach (string root in ShortcutRoots())
            {
                if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
                    continue;

                string[] links;
                try
                {
                    links = Directory.GetFiles(root, "*.lnk", SearchOption.AllDirectories);
                }
                catch (Exception)
                {
                    continue;
                }

                foreach (string link in links)
                {
                    string target;
                    string arguments;
                    string workDir;
                    if (!TryReadShortcut(link, out target, out arguments, out workDir))
                        continue;

                    string blob = (target ?? "") + "\n" + (arguments ?? "") + "\n" + (workDir ?? "");
                    bool ps1 = blob.IndexOf("ARES35-Launcher.ps1", StringComparison.OrdinalIgnoreCase) >= 0;
                    bool client = blob.IndexOf("FirefallClient.exe", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!ps1 && !client)
                        continue;

                    string game = FolderFromShortcut(target, arguments, workDir);
                    if (!Statics.IsFirefallInstallValid(game))
                        continue;

                    var found = new FirefallDetection
                    {
                        Path = game,
                        Detail = "Found " + game + " from the shortcut " + Path.GetFileName(link) + "."
                    };
                    if (ps1)
                        return found;
                    if (clientHit == null)
                        clientHit = found;
                }
            }

            return clientHit;
        }

        private static IEnumerable<string> ShortcutRoots()
        {
            yield return Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            yield return Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
            yield return Environment.GetFolderPath(Environment.SpecialFolder.StartMenu);
            yield return Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu);
        }

        private static bool TryReadShortcut(string lnkPath, out string target, out string arguments, out string workDir)
        {
            target = "";
            arguments = "";
            workDir = "";
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null)
                    return false;

                dynamic shell = Activator.CreateInstance(shellType);
                dynamic shortcut = shell.CreateShortcut(lnkPath);
                target = shortcut.TargetPath as string ?? "";
                arguments = shortcut.Arguments as string ?? "";
                workDir = shortcut.WorkingDirectory as string ?? "";
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static string FolderFromShortcut(string target, string arguments, string workDir)
        {
            string fromPs1 = DirectoryOfFile(arguments, "ARES35-Launcher.ps1");
            if (string.IsNullOrEmpty(fromPs1))
                fromPs1 = DirectoryOfFile(target, "ARES35-Launcher.ps1");
            if (Statics.IsFirefallInstallValid(fromPs1))
                return fromPs1;

            string client = FullPathOfFile(target, "FirefallClient.exe");
            if (string.IsNullOrEmpty(client))
                client = FullPathOfFile(arguments, "FirefallClient.exe");
            if (!string.IsNullOrEmpty(client))
            {
                string bin = Path.GetDirectoryName(client);
                string system = string.IsNullOrEmpty(bin) ? "" : Path.GetDirectoryName(bin);
                string game = string.IsNullOrEmpty(system) ? "" : Path.GetDirectoryName(system);
                if (Statics.IsFirefallInstallValid(game))
                    return game;
            }

            if (!string.IsNullOrEmpty(workDir) && Statics.IsFirefallInstallValid(workDir))
                return workDir;

            return "";
        }

        private static string DirectoryOfFile(string text, string fileName)
        {
            string full = FullPathOfFile(text, fileName);
            if (string.IsNullOrEmpty(full))
                return "";
            return Path.GetDirectoryName(full) ?? "";
        }

        private static string FullPathOfFile(string text, string fileName)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(fileName))
                return "";

            int at = text.IndexOf(fileName, StringComparison.OrdinalIgnoreCase);
            if (at < 0)
                return "";

            int end = at + fileName.Length;
            int start = at;
            while (start > 0)
            {
                char c = text[start - 1];
                if (c == '"' || c == '\'' || c == '\r' || c == '\n')
                    break;
                start--;
            }

            string slice = text.Substring(start, end - start).Trim().Trim('"').Trim('\'');
            int drive = -1;
            for (int i = 0; i + 2 < slice.Length; i++)
            {
                if (char.IsLetter(slice[i]) && slice[i + 1] == ':' && (slice[i + 2] == '\\' || slice[i + 2] == '/'))
                    drive = i;
            }
            if (drive > 0)
                slice = slice.Substring(drive);
            return slice.Replace('/', '\\').Trim();
        }

        private static string FromKnownFolders()
        {
            var roots = new List<string>();
            roots.Add(@"C:\");
            try
            {
                foreach (DriveInfo drive in DriveInfo.GetDrives())
                {
                    if (drive.DriveType != DriveType.Fixed || !drive.IsReady)
                        continue;
                    string root = drive.RootDirectory.FullName;
                    bool seen = false;
                    foreach (string have in roots)
                    {
                        if (string.Equals(have, root, StringComparison.OrdinalIgnoreCase))
                            seen = true;
                    }
                    if (!seen)
                        roots.Add(root);
                }
            }
            catch (Exception)
            {
            }

            foreach (string root in roots)
            {
                foreach (string name in FolderNames)
                {
                    string candidate = Path.Combine(root, name);
                    if (Statics.IsFirefallInstallValid(candidate))
                        return candidate;
                }
            }

            return "";
        }
    }
}
