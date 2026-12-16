using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using Meldii.AddonProviders;

namespace Meldii
{
    /// <summary>
    /// The melder_info.ini text inside an addon zip.
    /// Keys match what AddonMetaData.ReadFromIni accepts.
    /// </summary>
    public class MelderInfoDocument
    {
        public const string DefaultDest = "gui/components/MainUI/Addons";

        public static readonly string[] CommonDestinations = new[]
        {
            "gui/components/MainUI/Addons",
            "gui/components/MainUI",
            "gui/components",
            "gui"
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
        public string ProviderType = AddonProviderType.FirefallForums.ToString();
        public bool ProviderTypeExplicit = false;
        public List<string> Remove = new List<string>();
        public List<string> Ignore = new List<string>();
        public List<string> Installed = new List<string>();

        public static MelderInfoDocument Blank()
        {
            return new MelderInfoDocument();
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
            string name = Path.GetFileNameWithoutExtension(zipPath ?? "");
            if (string.IsNullOrWhiteSpace(name))
                return "";
            return name.Replace('_', ' ').Trim();
        }

        public static string GuessDest(string zipPath)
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
                return DefaultDest;
            }

            if (files.Count == 0)
                return DefaultDest;

            foreach (string file in files)
            {
                if (file.IndexOf("gui/components/MainUI/Addons", StringComparison.OrdinalIgnoreCase) >= 0)
                    return DefaultDest;
            }

            string prefix = CommonDirectory(files);
            if (prefix.StartsWith("gui/components", StringComparison.OrdinalIgnoreCase))
                return "gui/components";
            if (prefix.StartsWith("gui", StringComparison.OrdinalIgnoreCase))
                return "gui";

            return DefaultDest;
        }

        public static MelderInfoDocument Read(TextReader reader)
        {
            var doc = new MelderInfoDocument();
            doc.ProviderType = AddonProviderType.FirefallForums.ToString();
            doc.ProviderTypeExplicit = false;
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
                        case "patch":
                            doc.Compatible = value;
                            break;
                        case "url":
                            doc.Url = value;
                            break;
                        case "source":
                            doc.Source = value;
                            break;
                        case "updateurl":
                        case "dlurl":
                            doc.UpdateUrl = value;
                            break;
                        case "desc":
                        case "description":
                            descContinue = true;
                            doc.Description = value;
                            break;
                        case "dest":
                        case "destination":
                            doc.Dest = value;
                            break;
                        case "providertype":
                            doc.ProviderType = value;
                            doc.ProviderTypeExplicit = true;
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
            if (!string.IsNullOrWhiteSpace(Compatible))
                text.AppendLine("COMPATIBLE=" + Compatible.Trim());
            if (!string.IsNullOrWhiteSpace(Url))
                text.AppendLine("URL=" + Url.Trim());
            text.AppendLine("DEST=" + (Dest ?? "").Trim());
            AppendDesc(text, Description);

            if (!string.IsNullOrWhiteSpace(Source))
                text.AppendLine("SOURCE=" + Source.Trim());
            if (!string.IsNullOrWhiteSpace(UpdateUrl))
                text.AppendLine("UPDATEURL=" + UpdateUrl.Trim());
            if (ProviderTypeExplicit || !IsDefaultProvider(ProviderType))
                text.AppendLine("PROVIDERTYPE=" + (string.IsNullOrWhiteSpace(ProviderType) ? AddonProviderType.FirefallForums.ToString() : ProviderType.Trim()));

            AppendList(text, "REMOVE", Remove);
            AppendList(text, "IGNORE", Ignore);
            AppendList(text, "INSTALLED", Installed);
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

        private static void AppendDesc(StringBuilder text, string description)
        {
            string desc = description ?? "";
            desc = desc.Replace("\r\n", "\n").Replace('\r', '\n');
            string[] lines = desc.Split('\n');
            text.Append("DESC=" + lines[0]);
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

        private static bool IsDefaultProvider(string value)
        {
            return string.IsNullOrWhiteSpace(value)
                || string.Equals(value.Trim(), AddonProviderType.FirefallForums.ToString(), StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsIniName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return false;
            return string.Equals(Path.GetFileName(name), Statics.MelderInfoFileName, StringComparison.OrdinalIgnoreCase);
        }

        private static string CommonDirectory(List<string> files)
        {
            string prefix = null;
            foreach (string file in files)
            {
                int slash = file.LastIndexOf('/');
                string dir = slash < 0 ? "" : file.Substring(0, slash);
                if (prefix == null)
                {
                    prefix = dir;
                    continue;
                }
                while (prefix.Length > 0 && !dir.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    int cut = prefix.LastIndexOf('/');
                    prefix = cut < 0 ? "" : prefix.Substring(0, cut);
                }
            }
            return prefix ?? "";
        }
    }

    public enum ZipIniState
    {
        Present,
        Missing,
        Unreadable
    }
}
