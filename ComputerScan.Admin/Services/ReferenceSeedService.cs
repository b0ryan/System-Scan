using System;
using System.Data.SQLite;
using System.IO;
using System.Text;
using ComputerScan.Admin.Data;

namespace ComputerScan.Admin.Services
{
    public static class ReferenceSeedService
    {
        public static bool TrySeedFromExample(string appDir, string databasePath)
        {
            var example = FindExampleReference(appDir);
            if (example == null) return false;

            using (var conn = DatabaseInitializer.Open(databasePath))
            {
                if (ReferenceItemRepository.CountAll(conn) > 0) return false;
                SeedFromClientCsv(conn, example);
            }
            return true;
        }

        private static string FindExampleReference(string appDir)
        {
            var candidates = new[]
            {
                Path.Combine(appDir, "examples", "справочник.example.csv"),
                Path.Combine(appDir, "справочник.example.csv"),
                Path.GetFullPath(Path.Combine(appDir, "..", "..", "..", "..", "example", "справочник.example.csv"))
            };
            foreach (var path in candidates)
            {
                if (File.Exists(path)) return path;
            }

            return null;
        }

        public static void SeedFromClientCsv(SQLiteConnection conn, string csvPath)
        {
            foreach (var line in File.ReadAllLines(csvPath, Encoding.UTF8))
            {
                var t = line.Trim();
                if (t.Length == 0 || t.StartsWith("Список", StringComparison.OrdinalIgnoreCase)) continue;
                var parts = t.Split(';');
                if (parts.Length < 2) continue;
                var list = parts[0].Trim();
                var val = parts[1].Trim();
                if (val.Length == 0) continue;
                if (!IsClientList(list)) continue;
                try { ReferenceItemRepository.Add(conn, list, val); }
                catch (InvalidOperationException) { }
            }
        }

        private static bool IsClientList(string list)
        {
            return list.Equals(ReferenceListNames.EquipmentType, StringComparison.OrdinalIgnoreCase)
                   || list.Equals(ReferenceListNames.Address, StringComparison.OrdinalIgnoreCase);
        }
    }
}