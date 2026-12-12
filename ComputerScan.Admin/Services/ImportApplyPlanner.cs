using System;
using System.Collections.Generic;
using System.Data.SQLite;
using ComputerScan.Client.Models;

namespace ComputerScan.Admin.Services
{
    public static class ImportApplyPlanner
    {
        public static List<InventoryRecord> SelectRecordsToApply(SQLiteConnection conn, IList<InventoryRecord> records)
        {
            var list = new List<InventoryRecord>();
            if (records == null) return list;

            foreach (var rec in records)
            {
                if (string.IsNullOrWhiteSpace(rec.Fio)) continue;
                if (WasRowImported(conn, rec.Fio, rec.ScanDate)) continue;

                string lastScan = null;
                if (TryGetPersonLastScan(conn, rec.Fio, out lastScan) &&
                    !ScanDateHelper.IsNewerThan(rec.ScanDate, lastScan))
                    continue;

                list.Add(rec);
            }

            return list;
        }

        private static bool WasRowImported(SQLiteConnection conn, string fio, string scanDate)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT COUNT(*) FROM ImportedRow WHERE Fio = @f AND ScanDate = @d";
                cmd.Parameters.AddWithValue("@f", fio);
                cmd.Parameters.AddWithValue("@d", scanDate ?? "");
                return (long)cmd.ExecuteScalar() > 0;
            }
        }

        private static bool TryGetPersonLastScan(SQLiteConnection conn, string fio, out string lastScan)
        {
            lastScan = null;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT LastScanDate FROM Person WHERE Fio = @f LIMIT 1";
                cmd.Parameters.AddWithValue("@f", fio);
                var o = cmd.ExecuteScalar();
                if (o == null || o == DBNull.Value) return false;
                lastScan = o.ToString();
                return true;
            }
        }
    }
}