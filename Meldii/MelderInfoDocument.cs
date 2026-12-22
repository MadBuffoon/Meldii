using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Meldii
{
    /// <summary>
    /// The melder_info.ini text inside an addon zip.
    /// Keys match what AddonMetaData.ReadFromIni accepts.
    /// </summary>
    public class MelderInfoDocument
    {
        public const string DefaultDest = "gui/components/MainUI/Addons";
        public const string AddonsFolderLabel = "Addons Folder (%USERPROFILE%\\Documents\\Firefall\\Addons)";
        public const string LegacyAddonsFolderLabel = "Addons Folder (Documents\\Firefall\\Addons)";
        public const string UserProfileAddonsPath = "%USERPROFILE%\\Documents\\Firefall\\Addons";
        public const string CustomDestinationChoice = "Custom...";

        public static readonly string[] CommonDestinations = new[]
        {
            AddonsFolderLabel,
            "gui",
            "gui/lib",
            "gui/skins",
            "gui/components/MainUI",
            "gui/components/MainUI/HUD",
            "gui/components/MainUI/HUD/ActionBar",
            "gui/components/MainUI/HUD/Reticle",
            "gui/components/MainUI/HUD/Squad",
            "gui/components/MainUI/Panels",
            "gui/components/MainUI/Panels/Market",
            "gui/components/MainUI/Panels/R5Chat"
        };

        public string Title = "";
        public string Author = "";
        public string Version = "1.0";
        public string Compatible = "";
        public string Url = "";
        public string Dest = DefaultDest;
        public string Description = "";
        public string Source = "";
        public string UpdateUrl = "";
        public List<string> Remove = new List<string>();
        public List<string> Ignore = new List<string>();
        public List<string> Installed = new List<string>();

        // Which word the file used. New files use the modern names.
        public string PatchKey = "PATCH";
        public string DestKey = "DESTINATION";
        public string DescKey = "DESCRIPTION";
        public string UpdateKey = "UPDATEURL";
        public bool SawPatch;
        public bool SawUrl;
        public bool SawDesc;
        public bool SawUpdate;
        public List<string> UnknownLines = new List<string>();

        public static MelderInfoDocument Blank()
        {
            return new MelderInfoDocument();
        }

        /// <summary>
        /// Maps a stored destination to the Manifest Editor label.
        /// Blank and the legacy Melder path gui/components/MainUI/Addons become AddonsFolderLabel.
        /// </summary>
        public static string FormatDestinationForDisplay(string rawDest)
        {
            if (IsAddonsFolderDestination(rawDest))
                return AddonsFolderLabel;
            return (rawDest ?? "").Trim();
        }

        /// <summary>
        /// Maps editor text back to the value written in melder_info.ini.
        /// The Addons Folder choice stays gui/components/MainUI/Addons for Melder compatibility.
        /// </summary>
        public static string NormalizeDestinationForSave(string uiText)
        {
            if (IsAddonsFolderDestination(uiText))
                return DefaultDest;

            string text = (uiText ?? "").Trim().Replace('\\', '/');
            return text.Trim('/');
        }

        /// <summary>
        /// Returns the matching CommonDestinations entry, or null when the destination is custom.
        /// </summary>
        public static string FindPresetDestination(string rawDest)
        {
            if (IsAddonsFolderDestination(rawDest))
                return AddonsFolderLabel;

            string display = FormatDestinationForDisplay(rawDest);
            foreach (string preset in CommonDestinations)
            {
                if (DestinationsMatch(display, preset) || DestinationsMatch(rawDest, preset))
                    return preset;
            }
            return null;
        }

        public static bool IsAddonsFolderDestination(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return true;

            string trimmed = text.Trim();
            if (string.Equals(trimmed, AddonsFolderLabel, StringComparison.OrdinalIgnoreCase)
                || string.Equals(trimmed, LegacyAddonsFolderLabel, StringComparison.OrdinalIgnoreCase))
                return true;

            string normalized = trimmed.Replace('\\', '/').Trim('/');
            if (string.Equals(normalized, DefaultDest, StringComparison.OrdinalIgnoreCase))
                return true;
            return string.Equals(normalized, UserProfileAddonsPath.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase);
        }

        public static DestinationInstallPreview DescribeInstallTarget(
            string uiText,
            string addonsFolder,
            string firefallInstallPath,
            IEnumerable<string> blacklistedPaths)
        {
            var preview = new DestinationInstallPreview();
            bool addonsFolderChoice = IsAddonsFolderDestination(uiText);
            string saveDest = NormalizeDestinationForSave(uiText);

            preview.IsAddonsFolder = addonsFolderChoice;
            preview.IsCoreUiMod = !addonsFolderChoice;

            if (addonsFolderChoice)
            {
                preview.ResolvedFullPath = addonsFolder ?? "";
                preview.Summary = "Installs to: " + preview.ResolvedFullPath
                    + "  (Addons Folder — writes gui/components/MainUI/Addons in melder_info.ini)";
            }
            else
            {
                string gameRoot = string.IsNullOrWhiteSpace(firefallInstallPath)
                    ? "<Firefall folder>"
                    : firefallInstallPath.Trim().TrimEnd('\\', '/');
                string relative = (saveDest ?? "").Replace('/', '\\');
                preview.ResolvedFullPath = string.IsNullOrEmpty(relative)
                    ? gameRoot + "\\system"
                    : gameRoot + "\\system\\" + relative;
                preview.Summary = "Installs to: " + preview.ResolvedFullPath
                    + "  (Core UI / Game Folder Mod)";
            }

            preview.IsBlacklisted = HitsBlacklistedPath(saveDest, preview.ResolvedFullPath, blacklistedPaths);
            if (preview.IsBlacklisted)
            {
                preview.Summary = "Blocked path: Meldii does not allow installing into \\bin\\, \\gui\\UISets\\, or \\gui\\components\\LoginUI\\.";
            }

            return preview;
        }

        private static bool DestinationsMatch(string left, string right)
        {
            if (IsAddonsFolderDestination(left) || IsAddonsFolderDestination(right))
                return IsAddonsFolderDestination(left) && IsAddonsFolderDestination(right);

            string a = (left ?? "").Trim().Replace('\\', '/').Trim('/');
            string b = (right ?? "").Trim().Replace('\\', '/').Trim('/');
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        private static bool HitsBlacklistedPath(string saveDest, string resolvedFullPath, IEnumerable<string> blacklistedPaths)
        {
            if (blacklistedPaths == null)
                return false;

            string destCheck = SlashPadded(saveDest);
            string resolvedCheck = SlashPadded(resolvedFullPath);

            foreach (string blocked in blacklistedPaths)
            {
                if (string.IsNullOrWhiteSpace(blocked))
                    continue;

                string needle = SlashPadded(blocked);
                if (needle == "\\")
                    continue;
                if (destCheck.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
                if (resolvedCheck.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            return false;
        }

        private static string SlashPadded(string path)
        {
            string normalized = (path ?? "").Replace('/', '\\').Trim('\\');
            return "\\" + normalized + "\\";
        }

        public static ZipIniState Inspect(string zipPath)
        {
            try
            {
                using (ZipArchive zip = ZipFile.OpenRead(zipPath))
                {
                    foreach (ZipArchiveEntry entry in zip.Entries)
                    {
                        if (IsIniName(entry.Name))
                            return ZipIniState.Present;
                    }
                    return ZipIniState.Missing;
                }
            }
            catch (Exception)
            {
                return ZipIniState.Unreadable;
            }
        }

        public static MelderInfoDocument GuessFromZip(string zipPath)
        {
            var doc = new MelderInfoDocument();
            doc.Title = GuessTitle(zipPath);
            doc.Version = "1.0";
            doc.Dest = GuessDest(zipPath);
            return doc;
        }

        public static MelderInfoDocument ReadFromZip(string zipPath)
        {
            using (ZipArchive zip = ZipFile.OpenRead(zipPath))
            {
                foreach (ZipArchiveEntry entry in zip.Entries)
                {
                    if (!IsIniName(entry.Name))
                        continue;
                    using (var reader = new StreamReader(entry.Open()))
                        return Read(reader);
                }
            }
            return null;
        }

        public static string GuessTitle(string zipPath)
        {
            string folder = SingleTopFolder(ListZipFiles(zipPath));
            if (!string.IsNullOrEmpty(folder))
                return folder;
            string name = Path.GetFileNameWithoutExtension(zipPath ?? "");
            return string.IsNullOrWhiteSpace(name) ? "" : name.Trim();
        }

        public static string GuessDest(string zipPath)
        {
            List<string> files = ListZipFiles(zipPath);
            foreach (string file in files)
            {
                string leaf = Path.GetFileName(file.Replace('\\', '/'));
                if (leaf.StartsWith("lib_", StringComparison.OrdinalIgnoreCase)
                    && leaf.EndsWith(".lua", StringComparison.OrdinalIgnoreCase))
                    return "gui/lib";
            }

            foreach (string file in files)
            {
                string leaf = Path.GetFileName(file.Replace('\\', '/'));
                if (leaf.EndsWith(".lua", StringComparison.OrdinalIgnoreCase)
                    || leaf.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
                    return DefaultDest;
            }

            return DefaultDest;
        }

        private static List<string> ListZipFiles(string zipPath)
        {
            var files = new List<string>();
            try
            {
                using (ZipArchive zip = ZipFile.OpenRead(zipPath))
                {
                    foreach (ZipArchiveEntry entry in zip.Entries)
                    {
                        if (string.IsNullOrEmpty(entry.Name) || IsIniName(entry.Name))
                            continue;
                        files.Add(entry.FullName.Replace('\\', '/'));
                    }
                }
            }
            catch (Exception)
            {
            }
            return files;
        }

        private static string SingleTopFolder(List<string> files)
        {
            string top = null;
            if (files == null || files.Count == 0)
                return "";
            foreach (string file in files)
            {
                string path = file.Replace('\\', '/').TrimStart('/');
                int slash = path.IndexOf('/');
                if (slash <= 0)
                    return "";
                string folder = path.Substring(0, slash);
                if (top == null)
                    top = folder;
                else if (!string.Equals(top, folder, StringComparison.OrdinalIgnoreCase))
                    return "";
            }
            return top ?? "";
        }

        public static MelderInfoDocument Read(TextReader reader)
        {
            var doc = new MelderInfoDocument();
            bool descContinue = false;

            while (reader.Peek() != -1)
            {
                string line = reader.ReadLine();
                if (line == null)
                    break;

                int sep = line.IndexOf('=');
                if (sep != -1)
                {
                    string key = line.Substring(0, sep).Trim().ToLowerInvariant();
                    string value = line.Substring(sep + 1).Trim();
                    descContinue = false;

                    switch (key)
                    {
                        case "title":
                            doc.Title = value;
                            break;
                        case "author":
                            doc.Author = value;
                            break;
                        case "version":
                            doc.Version = value;
                            break;
                        case "compatible":
                            doc.Compatible = value;
                            doc.PatchKey = "COMPATIBLE";
                            doc.SawPatch = true;
                            break;
                        case "patch":
                            doc.Compatible = value;
                            doc.PatchKey = "PATCH";
                            doc.SawPatch = true;
                            break;
                        case "url":
                            doc.Url = value;
                            doc.SawUrl = true;
                            break;
                        case "source":
                            doc.Source = value;
                            break;
                        case "updateurl":
                            doc.UpdateUrl = value;
                            doc.UpdateKey = "UPDATEURL";
                            doc.SawUpdate = true;
                            break;
                        case "dlurl":
                            doc.UpdateUrl = value;
                            doc.UpdateKey = "DLURL";
                            doc.SawUpdate = true;
                            break;
                        case "desc":
                            descContinue = true;
                            doc.Description = value;
                            doc.DescKey = "DESC";
                            doc.SawDesc = true;
                            break;
                        case "description":
                            descContinue = true;
                            doc.Description = value;
                            doc.DescKey = "DESCRIPTION";
                            doc.SawDesc = true;
                            break;
                        case "dest":
                            doc.Dest = value;
                            doc.DestKey = "DEST";
                            break;
                        case "destination":
                            doc.Dest = value;
                            doc.DestKey = "DESTINATION";
                            break;
                        case "providertype":
                            // Old online provider name, including "git". Kept on the file when editing. Never contacted.
                            doc.UnknownLines.Add(line);
                            break;
                        default:
                            doc.UnknownLines.Add(line);
                            break;
                        case "remove":
                            if (value.Length > 0)
                                doc.Remove.Add(value);
                            break;
                        case "ignore":
                            if (value.Length > 0 && !IsIniName(value))
                                doc.Ignore.Add(value);
                            break;
                        case "installed":
                            if (value.Length > 0)
                                doc.Installed.Add(value);
                            break;
                    }
                }
                else if (descContinue)
                {
                    doc.Description += "\n" + line;
                }
            }

            if (string.IsNullOrWhiteSpace(doc.Version))
                doc.Version = "1.0";
            if (string.IsNullOrWhiteSpace(doc.Dest))
                doc.Dest = DefaultDest;
            return doc;
        }

        public string ToIniText()
        {
            string version = string.IsNullOrWhiteSpace(Version) ? "1.0" : Version.Trim();
            var text = new StringBuilder();
            text.AppendLine("TITLE=" + (Title ?? "").Trim());
            text.AppendLine("AUTHOR=" + (Author ?? "").Trim());
            text.AppendLine("VERSION=" + version);
            if (SawPatch || !string.IsNullOrWhiteSpace(Compatible))
                text.AppendLine(PatchKey + "=" + (Compatible ?? "").Trim());
            if (SawUrl || !string.IsNullOrWhiteSpace(Url))
                text.AppendLine("URL=" + (Url ?? "").Trim());
            text.AppendLine(DestKey + "=" + (Dest ?? "").Trim());
            if (SawDesc || !string.IsNullOrWhiteSpace(Description))
                AppendDesc(text, DescKey, Description);

            if (!string.IsNullOrWhiteSpace(Source))
                text.AppendLine("SOURCE=" + Source.Trim());
            if (SawUpdate || !string.IsNullOrWhiteSpace(UpdateUrl))
                text.AppendLine(UpdateKey + "=" + (UpdateUrl ?? "").Trim());

            AppendList(text, "REMOVE", Remove);
            AppendList(text, "IGNORE", Ignore);
            AppendList(text, "INSTALLED", Installed);

            if (UnknownLines != null)
            {
                foreach (string line in UnknownLines)
                {
                    if (!string.IsNullOrWhiteSpace(line))
                        text.AppendLine(line.TrimEnd('\r'));
                }
            }
            return text.ToString();
        }

        public static void WriteIniIntoZip(string zipPath, string iniText)
        {
            string temp = zipPath + ".newzip";
            if (File.Exists(temp))
                File.Delete(temp);

            try
            {
                using (ZipArchive input = ZipFile.OpenRead(zipPath))
                using (ZipArchive output = ZipFile.Open(temp, ZipArchiveMode.Create))
                {
                    foreach (ZipArchiveEntry entry in input.Entries)
                    {
                        if (string.IsNullOrEmpty(entry.Name) || IsIniName(entry.Name))
                            continue;

                        ZipArchiveEntry created = output.CreateEntry(entry.FullName, CompressionLevel.Optimal);
                        using (Stream src = entry.Open())
                        using (Stream dst = created.Open())
                            src.CopyTo(dst);
                    }

                    ZipArchiveEntry iniEntry = output.CreateEntry(Statics.MelderInfoFileName, CompressionLevel.Optimal);
                    using (var writer = new StreamWriter(iniEntry.Open(), new UTF8Encoding(false)))
                        writer.Write(iniText);
                }

                File.Replace(temp, zipPath, null);
            }
            finally
            {
                if (File.Exists(temp))
                {
                    try { File.Delete(temp); }
                    catch (Exception) { }
                }
            }
        }

        /// <summary>
        /// Puts the ini in a library copy. The source zip is left unchanged when it is a different file.
        /// </summary>
        public static void CopyZipAndWriteIni(string sourceZip, string libraryZip, string iniText)
        {
            string sourceFull = Path.GetFullPath(sourceZip);
            string destFull = Path.GetFullPath(libraryZip);
            if (string.Equals(sourceFull, destFull, StringComparison.OrdinalIgnoreCase))
            {
                WriteIniIntoZip(destFull, iniText);
                return;
            }

            string folder = Path.GetDirectoryName(destFull);
            if (!string.IsNullOrEmpty(folder))
                Directory.CreateDirectory(folder);

            string partial = destFull + ".partial";
            if (File.Exists(partial))
                File.Delete(partial);

            try
            {
                File.Copy(sourceFull, partial, true);
                WriteIniIntoZip(partial, iniText);
                if (File.Exists(destFull))
                    File.Delete(destFull);
                File.Move(partial, destFull);
            }
            finally
            {
                if (File.Exists(partial))
                {
                    try { File.Delete(partial); }
                    catch (Exception) { }
                }
            }
        }

        private static void AppendDesc(StringBuilder text, string key, string description)
        {
            string desc = description ?? "";
            desc = desc.Replace("\r\n", "\n").Replace('\r', '\n');
            string[] lines = desc.Split('\n');
            text.Append(key + "=" + lines[0]);
            for (int i = 1; i < lines.Length; i++)
                text.Append("\n" + lines[i]);
            text.AppendLine();
        }

        private static void AppendList(StringBuilder text, string key, List<string> values)
        {
            if (values == null)
                return;
            foreach (string value in values)
            {
                if (string.IsNullOrWhiteSpace(value))
                    continue;
                text.AppendLine(key + "=" + value.Trim());
            }
        }

        private static bool IsIniName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return false;
            return string.Equals(Path.GetFileName(name), Statics.MelderInfoFileName, StringComparison.OrdinalIgnoreCase);
        }
    }

    public enum ZipIniState
    {
        Present,
        Missing,
        Unreadable
    }

    /// <summary>
    /// Where a Manifest Editor destination will install, and whether Meldii blocks that path.
    /// </summary>
    public class DestinationInstallPreview
    {
        public string ResolvedFullPath = "";
        public bool IsAddonsFolder;
        public bool IsCoreUiMod;
        public bool IsBlacklisted;
        public string Summary = "";
    }
}
