using System;
using System.Collections.Generic;
using System.Data.SQLite;

namespace ComputerScan.Admin.Services
{
    public sealed class WarehouseRefRow
    {
        public string Name { get; set; }
        public string Address { get; set; }

        public override string ToString()
        {
            if (string.IsNullOrWhiteSpace(Address)) return Name ?? "";
            return (Name ?? "") + " — " + Address;
        }
    }

    public static class WarehouseRefRepository
    {
        public static IList<WarehouseRefRow> ListAll(SQLiteConnection conn)
        {
            var list = new List<WarehouseRefRow>();
            foreach (var name in ReferenceItemRepository.GetValues(conn, ReferenceListNames.Warehouse))
            {
                list.Add(new WarehouseRefRow
                {
                    Name = name,
                    Address = GetAddress(conn, name) ?? ""
                });
            }

            return list;
        }

        public static string GetAddress(SQLiteConnection conn, string warehouseName)
        {
            if (string.IsNullOrWhiteSpace(warehouseName)) return "";
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    "SELECT Address FROM WarehouseRef WHERE WarehouseName = @w COLLATE NOCASE LIMIT 1";
                cmd.Parameters.AddWithValue("@w", warehouseName.Trim());
                var o = cmd.ExecuteScalar();
                if (o == null || o == DBNull.Value) return "";
                return o.ToString();
            }
        }

        public static void Upsert(SQLiteConnection conn, string warehouseName, string address)
        {
            var name = NormalizeName(warehouseName);
            var addr = (address ?? "").Trim();
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"
INSERT INTO WarehouseRef (WarehouseName, Address) VALUES (@w, @a)
ON CONFLICT(WarehouseName) DO UPDATE SET Address = @a";
                cmd.Parameters.AddWithValue("@w", name);
                cmd.Parameters.AddWithValue("@a", addr);
                cmd.ExecuteNonQuery();
            }
        }

        public static void Delete(SQLiteConnection conn, string warehouseName)
        {
            if (string.IsNullOrWhiteSpace(warehouseName)) return;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "DELETE FROM WarehouseRef WHERE WarehouseName = @w COLLATE NOCASE";
                cmd.Parameters.AddWithValue("@w", warehouseName.Trim());
                cmd.ExecuteNonQuery();
            }
        }

        public static void Rename(SQLiteConnection conn, string oldName, string newName)
        {
            var oldN = oldName?.Trim();
            var newN = NormalizeName(newName);
            if (string.IsNullOrEmpty(oldN) || string.Equals(oldN, newN, StringComparison.OrdinalIgnoreCase))
                return;

            var address = GetAddress(conn, oldN);
            Delete(conn, oldN);
            Upsert(conn, newN, address);

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    @"UPDATE Equipment SET WarehouseName = @nv WHERE WarehouseName = @ov COLLATE NOCASE";
                cmd.Parameters.AddWithValue("@ov", oldN);
                cmd.Parameters.AddWithValue("@nv", newN);
                cmd.ExecuteNonQuery();
            }
        }

        private static string NormalizeName(string warehouseName)
        {
            if (warehouseName == null) throw new ArgumentException("Пустое название склада.");
            var t = warehouseName.Trim();
            if (t.Length == 0) throw new ArgumentException("Пустое название склада.");
            return t;
        }
    }
}