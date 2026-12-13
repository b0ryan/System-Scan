using System;
using System.Collections.Generic;
using System.Data.SQLite;
using ComputerScan.Admin.Data;

namespace ComputerScan.Admin.Services
{
    public sealed class CartridgeCatalogRow
    {
        public int Id { get; set; }
        public string PrinterModel { get; set; }
        public string CartridgeName { get; set; }
        public string CartridgeAnalog { get; set; }
    }

    public static class CartridgeCatalogRepository
    {
        public static IList<CartridgeCatalogRow> ListAll(SQLiteConnection conn)
        {
            var list = new List<CartridgeCatalogRow>();
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    @"SELECT Id, PrinterModel, CartridgeName, CartridgeAnalog
                      FROM CartridgeCatalog ORDER BY PrinterModel COLLATE NOCASE, CartridgeName COLLATE NOCASE";
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                        list.Add(Read(r));
            }

            return list;
        }

        public static void Insert(SQLiteConnection conn, string printerModel, string cartridgeName, string analog)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    @"INSERT INTO CartridgeCatalog (PrinterModel, CartridgeName, CartridgeAnalog)
                      VALUES (@p, @c, @a)";
                cmd.Parameters.AddWithValue("@p", Norm(printerModel));
                cmd.Parameters.AddWithValue("@c", Norm(cartridgeName));
                cmd.Parameters.AddWithValue("@a", (analog ?? "").Trim());
                cmd.ExecuteNonQuery();
            }
        }

        public static void Update(SQLiteConnection conn, int id, string printerModel, string cartridgeName, string analog)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    @"UPDATE CartridgeCatalog SET PrinterModel=@p, CartridgeName=@c, CartridgeAnalog=@a WHERE Id=@id";
                cmd.Parameters.AddWithValue("@p", Norm(printerModel));
                cmd.Parameters.AddWithValue("@c", Norm(cartridgeName));
                cmd.Parameters.AddWithValue("@a", (analog ?? "").Trim());
                cmd.Parameters.AddWithValue("@id", id);
                cmd.ExecuteNonQuery();
            }
        }

        public static void Delete(SQLiteConnection conn, int id)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "DELETE FROM CartridgeCatalog WHERE Id=@id";
                cmd.Parameters.AddWithValue("@id", id);
                cmd.ExecuteNonQuery();
            }
        }

        public static IList<CartridgeCatalogRow> ForPrinterModel(SQLiteConnection conn, string printerModel)
        {
            var list = new List<CartridgeCatalogRow>();
            var model = (printerModel ?? "").Trim();
            if (model.Length == 0) return list;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    @"SELECT Id, PrinterModel, CartridgeName, CartridgeAnalog
                      FROM CartridgeCatalog WHERE PrinterModel = @p COLLATE NOCASE
                      ORDER BY CartridgeName COLLATE NOCASE";
                cmd.Parameters.AddWithValue("@p", model);
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                        list.Add(Read(r));
            }

            return list;
        }

        public static IList<string> DistinctCartridgeNames(SQLiteConnection conn)
        {
            var list = new List<string>();
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    "SELECT DISTINCT CartridgeName FROM CartridgeCatalog ORDER BY CartridgeName COLLATE NOCASE";
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                        list.Add(r.GetString(0));
            }

            return list;
        }

        public static CartridgeCatalogRow FindByCartridgeName(SQLiteConnection conn, string name)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    @"SELECT Id, PrinterModel, CartridgeName, CartridgeAnalog
                      FROM CartridgeCatalog WHERE CartridgeName = @n COLLATE NOCASE LIMIT 1";
                cmd.Parameters.AddWithValue("@n", (name ?? "").Trim());
                using (var r = cmd.ExecuteReader())
                    if (r.Read()) return Read(r);
            }

            return null;
        }

        private static CartridgeCatalogRow Read(SQLiteDataReader r)
        {
            return new CartridgeCatalogRow
            {
                Id = r.GetInt32(0),
                PrinterModel = r.IsDBNull(1) ? "" : r.GetString(1),
                CartridgeName = r.IsDBNull(2) ? "" : r.GetString(2),
                CartridgeAnalog = r.IsDBNull(3) ? "" : r.GetString(3)
            };
        }

        private static string Norm(string s)
        {
            var t = (s ?? "").Trim();
            if (t.Length == 0) throw new ArgumentException("Заполните поле.");
            return t;
        }
    }
}