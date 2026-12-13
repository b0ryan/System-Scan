using System;
using System.IO;
using System.Text;

namespace ComputerScan.Admin.Services
{
    public sealed class AdminConfig
    {
        public string DatabasePath { get; set; }
        /// <summary>Путь из настроек (для отображения при работе с временной копией).</summary>
        public string NominalDatabasePath { get; set; }
        public bool ReadOnlyDatabaseSnapshot { get; set; }
        public string ClientExePath { get; set; }
        public string ReferenceExportFolder { get; set; }
        public string DefaultSmbPath { get; set; }
        /// <summary>Последний адрес отделения в форме «Заправка картриджей» (только этот ПК).</summary>
        public string LastRefillAddress { get; set; }

        public static AdminConfig Load(string appDir)
        {
            var cfg = new AdminConfig
            {
                DatabasePath = Path.Combine(appDir, "inventory.db"),
                ReferenceExportFolder = appDir
            };

            var path = Path.Combine(appDir, "admin.settings");
            if (!File.Exists(path))
                return cfg;

            foreach (var line in File.ReadAllLines(path, Encoding.UTF8))
            {
                var t = line.Trim();
                if (t.Length == 0 || t.StartsWith("#")) continue;
                var eq = t.IndexOf('=');
                if (eq <= 0) continue;
                var key = t.Substring(0, eq).Trim();
                var val = t.Substring(eq + 1).Trim();
                switch (key.ToUpperInvariant())
                {
                    case "DATABASE_PATH": cfg.DatabasePath = val; break;
                    case "CLIENT_EXE_PATH": cfg.ClientExePath = val; break;
                    case "REFERENCE_EXPORT_FOLDER": cfg.ReferenceExportFolder = val; break;
                    case "DEFAULT_SMB_PATH": cfg.DefaultSmbPath = val; break;
                    case "LAST_REFILL_ADDRESS": cfg.LastRefillAddress = val; break;
                }
            }

            cfg.DatabasePath = ResolvePath(appDir, cfg.DatabasePath, Path.Combine(appDir, "inventory.db"));
            cfg.NominalDatabasePath = cfg.DatabasePath;
            if (!string.IsNullOrWhiteSpace(cfg.ClientExePath))
                cfg.ClientExePath = ResolvePath(appDir, cfg.ClientExePath, cfg.ClientExePath);
            if (string.IsNullOrWhiteSpace(cfg.ReferenceExportFolder))
                cfg.ReferenceExportFolder = appDir;
            else
                cfg.ReferenceExportFolder = ResolvePath(appDir, cfg.ReferenceExportFolder, appDir);

            return cfg;
        }

        private static string ResolvePath(string appDir, string value, string fallback)
        {
            if (string.IsNullOrWhiteSpace(value))
                return fallback;
            return Path.IsPathRooted(value)
                ? Path.GetFullPath(value)
                : Path.GetFullPath(Path.Combine(appDir, value));
        }

        public void Save(string appDir)
        {
            var path = Path.Combine(appDir, "admin.settings");
            var sb = new StringBuilder();
            sb.AppendLine("# ComputerScan.Admin");
            var dbForSettings = ReadOnlyDatabaseSnapshot
                ? (NominalDatabasePath ?? DatabasePath)
                : DatabasePath;
            sb.AppendLine("DATABASE_PATH=" + (DatabaseExclusiveSession.PathForSettings(dbForSettings) ?? ""));
            sb.AppendLine("CLIENT_EXE_PATH=" + (ClientExePath ?? ""));
            sb.AppendLine("REFERENCE_EXPORT_FOLDER=" + (ReferenceExportFolder ?? ""));
            sb.AppendLine("DEFAULT_SMB_PATH=" + (DefaultSmbPath ?? ""));
            sb.AppendLine("LAST_REFILL_ADDRESS=" + (LastRefillAddress ?? ""));
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        }
    }
}