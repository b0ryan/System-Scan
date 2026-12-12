using System;
using System.Data.SQLite;
using ComputerScan.Client.Models;

namespace ComputerScan.Admin.Services
{
    public static class PersonImportLookup
    {
        public static bool TryResolveActivePerson(SQLiteConnection conn, InventoryRecord rec, out long personId,
            out string lastScan)
        {
            return TryResolveActivePerson(conn, null, rec, out personId, out lastScan);
        }

        public static bool TryResolveActivePerson(SQLiteConnection conn, SQLiteTransaction trans, InventoryRecord rec,
            out long personId, out string lastScan)
        {
            personId = 0;
            lastScan = null;
            if (rec == null) return false;

            var fio = PersonArmIdentity.NormalizeFio(rec.Fio);
            var kab = PersonArmIdentity.NormalizeKabinet(rec.Kabinet);
            var addr = PersonArmIdentity.NormalizeAddress(rec.Address);

            using (var cmd = conn.CreateCommand())
            {
                if (trans != null) cmd.Transaction = trans;
                cmd.CommandText =
                    @"SELECT Id, LastScanDate FROM Person
                      WHERE Fio = @f AND Kabinet = @k AND Address = @a AND COALESCE(IsArchived, 0) = 0";
                cmd.Parameters.AddWithValue("@f", fio);
                cmd.Parameters.AddWithValue("@k", kab);
                cmd.Parameters.AddWithValue("@a", addr);
                using (var r = cmd.ExecuteReader())
                {
                    if (r.Read())
                    {
                        personId = r.GetInt64(0);
                        lastScan = r.IsDBNull(1) ? null : r.GetString(1);
                        return true;
                    }
                }
            }

            var csvBase = PersonArmIdentity.StripNumericSuffix(fio);
            long? matchedId = null;
            string matchedScan = null;
            var matchCount = 0;
            using (var cmd = conn.CreateCommand())
            {
                if (trans != null) cmd.Transaction = trans;
                cmd.CommandText =
                    @"SELECT Id, LastScanDate, Fio FROM Person
                      WHERE Kabinet = @k AND Address = @a AND COALESCE(IsArchived, 0) = 0";
                cmd.Parameters.AddWithValue("@k", kab);
                cmd.Parameters.AddWithValue("@a", addr);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        var dbFio = r.IsDBNull(2) ? "" : r.GetString(2);
                        if (!string.Equals(PersonArmIdentity.StripNumericSuffix(dbFio), csvBase,
                                StringComparison.CurrentCultureIgnoreCase))
                            continue;
                        matchCount++;
                        matchedId = r.GetInt64(0);
                        matchedScan = r.IsDBNull(1) ? null : r.GetString(1);
                    }
                }
            }

            if (matchCount != 1 || !matchedId.HasValue) return false;
            personId = matchedId.Value;
            lastScan = matchedScan;
            return true;
        }
    }
}