using System;
using System.Globalization;
using System.IO;

namespace ComputerScan.Admin.Services
{
    public static class JournalRename
    {
        public static string TryRenameToJournal(string csvPath)
        {
            if (string.IsNullOrWhiteSpace(csvPath) || !File.Exists(csvPath))
                throw new FileNotFoundException("Файл не найден", csvPath);

            var dir = Path.GetDirectoryName(csvPath);
            var name = Path.GetFileNameWithoutExtension(csvPath);
            var ext = Path.GetExtension(csvPath);
            if (string.IsNullOrEmpty(ext)) ext = ".csv";

            var stamp = DateTime.Now.ToString("dd_MM_yyyy_HH_mm", CultureInfo.InvariantCulture);
            var newName = name + "_journal_" + stamp + ext;
            var target = Path.Combine(dir ?? "", newName);

            if (File.Exists(target))
            {
                stamp = DateTime.Now.ToString("dd_MM_yyyy_HH_mm_ss", CultureInfo.InvariantCulture);
                newName = name + "_journal_" + stamp + ext;
                target = Path.Combine(dir ?? "", newName);
            }

            File.Move(csvPath, target);
            return target;
        }
    }
}