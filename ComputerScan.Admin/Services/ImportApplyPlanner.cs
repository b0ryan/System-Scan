using System;
using System.Collections.Generic;
using System.Data.SQLite;
using ComputerScan.Client.Models;

namespace ComputerScan.Admin.Services
{
    public static class ImportApplyPlanner
    {
        public static List<InventoryRecord> SelectRecordsToApply(SQLiteConnection conn, IList<InventoryRecord> records,
            ImportRowKind[] rowKinds)
        {
            var list = new List<InventoryRecord>();
            if (records == null) return list;

            for (var i = 0; i < records.Count; i++)
            {
                var rec = records[i];
                var kind = rowKinds != null && i < rowKinds.Length
                    ? rowKinds[i]
                    : ImportRowPreparation.Classify(rec);
                if (ShouldApply(conn, rec, kind))
                    list.Add(rec);
            }

            return list;
        }

        public static bool ShouldApply(SQLiteConnection conn, InventoryRecord rec, ImportRowKind kind)
        {
            if (rec == null) return false;

            var dedup = ImportRowPreparation.DedupFio(rec, kind);
            if (WasRowImported(conn, dedup, rec.ScanDate)) return false;

            if (kind == ImportRowKind.DispositionOnly) return true;

            string lastScan = null;
            if (PersonImportLookup.TryResolveActivePerson(conn, rec, out _, out lastScan) &&
                !ScanDateHelper.IsNewerThan(rec.ScanDate, lastScan))
                return false;

            return true;
        }

        private static bool WasRowImported(SQLiteConnection conn, string dedupFio, string scanDate)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT COUNT(*) FROM ImportedRow WHERE Fio = @f AND ScanDate = @d";
                cmd.Parameters.AddWithValue("@f", dedupFio ?? "");
                cmd.Parameters.AddWithValue("@d", scanDate ?? "");
                return (long)cmd.ExecuteScalar() > 0;
            }
        }
    }
}