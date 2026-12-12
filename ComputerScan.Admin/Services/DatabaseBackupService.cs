using System;
using System.IO;

namespace ComputerScan.Admin.Services
{
    public static class DatabaseBackupService
    {
        public const string BackupFolderName = "backup";

        public static string GetBackupDirectory(string databasePath)
        {
            if (string.IsNullOrWhiteSpace(databasePath))
                throw new ArgumentException("Путь к БД не задан.", nameof(databasePath));
            var dir = Path.GetDirectoryName(Path.GetFullPath(databasePath));
            if (string.IsNullOrEmpty(dir))
                dir = AppDomain.CurrentDomain.BaseDirectory;
            return Path.Combine(dir, BackupFolderName);
        }

        /// <summary>Копия inventory.db в подпапку backup рядом с файлом БД.</summary>
        public static bool TryCreateStartupBackup(string databasePath, out string backupPath, out string error)
        {
            backupPath = null;
            error = null;
            if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath))
                return true;

            try
            {
                var backupDir = GetBackupDirectory(databasePath);
                Directory.CreateDirectory(backupDir);
                var stamp = DateTime.Now.ToString("dd_MM_yyyy_HH_mm");
                backupPath = AllocateUniqueBackupPath(backupDir, stamp);
                File.Copy(databasePath, backupPath, overwrite: false);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        /// <summary>inventory_{stamp}.db или inventory_{stamp}-1.db, -2.db, … если имя занято.</summary>
        internal static string AllocateUniqueBackupPath(string backupDir, string stamp)
        {
            var baseName = "inventory_" + stamp;
            var path = Path.Combine(backupDir, baseName + ".db");
            if (!File.Exists(path))
                return path;

            for (var i = 1; i < 10000; i++)
            {
                path = Path.Combine(backupDir, baseName + "-" + i + ".db");
                if (!File.Exists(path))
                    return path;
            }

            throw new IOException("Не удалось подобрать свободное имя резервной копии в папке: " + backupDir);
        }
    }
}