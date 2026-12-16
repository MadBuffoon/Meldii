using System;
using System.IO;
using System.IO.Compression;

namespace Meldii
{
    /// <summary>
    /// Small wrapper around System.IO.Compression so addon install code does not depend on DotNetZip.
    /// </summary>
    public static class AddonZip
    {
        public static bool IsSafeEntryName(string fullName)
        {
            if (string.IsNullOrWhiteSpace(fullName))
                return false;

            string normalized = fullName.Replace('\\', '/');
            if (normalized.StartsWith("/") || normalized.IndexOf(':') >= 0)
                return false;

            string[] parts = normalized.Split('/');
            foreach (string part in parts)
            {
                if (part == "..")
                    return false;
            }

            return true;
        }

        public static void ExtractEntry(ZipArchiveEntry entry, string destDirectory, bool overwrite)
        {
            if (entry == null || string.IsNullOrEmpty(entry.Name))
                return;
            if (!IsSafeEntryName(entry.FullName) || string.IsNullOrWhiteSpace(destDirectory))
                return;

            string relative = entry.FullName.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
            relative = relative.TrimStart(Path.DirectorySeparatorChar);

            string root = Path.GetFullPath(destDirectory);
            string target = Path.GetFullPath(Path.Combine(root, relative));
            string rootPrefix = root.EndsWith(Path.DirectorySeparatorChar.ToString())
                ? root
                : root + Path.DirectorySeparatorChar;

            if (!target.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(target, root, StringComparison.OrdinalIgnoreCase))
                return;

            string dir = Path.GetDirectoryName(target);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            if (!overwrite && File.Exists(target))
                return;

            entry.ExtractToFile(target, overwrite);
        }
    }
}
