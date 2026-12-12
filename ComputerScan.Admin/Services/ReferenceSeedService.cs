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
            var example = Path.Combine(appDir, "справочник.example.csv");
            if (!File.Exists(example))
            {
                var alt = Path.GetFullPath(Path.Combine(appDir, "..", "..", "..", "..", "справочник.example.csv"));
                if (File.Exists(alt)) example = alt;
                else return false;
            }

            using (var conn = DatabaseInitializer.Open(databasePath))
            {
                if (ReferenceItemRepository.CountAll(conn) > 0) return false;
                SeedFromClientCsv(conn, example);
            }
            return true;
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