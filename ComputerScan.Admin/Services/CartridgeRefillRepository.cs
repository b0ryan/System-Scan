using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using ComputerScan.Admin.Data;

namespace ComputerScan.Admin.Services
{
    public sealed class CartridgeRefillRequestSummary
    {
        public long Id { get; set; }
        public string CreatedAt { get; set; }
        public string Address { get; set; }
        public int TotalQuantity { get; set; }
    }

    public sealed class CartridgeRefillArchivedLine
    {
        public string PrinterInv { get; set; }
        public int Quantity { get; set; }
        public string PrinterModel { get; set; }
        public string CartridgeName { get; set; }
        public string CartridgeAnalog { get; set; }
        public string Fio { get; set; }
    }

    public sealed class CartridgeRefillRequestDetail
    {
        public long Id { get; set; }
        public string CreatedAt { get; set; }
        public string Address { get; set; }
        public string RequestText { get; set; }
        public int TotalQuantity { get; set; }
        public IList<CartridgeRefillArchivedLine> Lines { get; set; }
    }

    public sealed class CartridgeRefillDraftRow
    {
        public int Id { get; set; }
        public string Address { get; set; }
        public string Fio { get; set; }
        public string PrinterInv { get; set; }
        public string PrinterModel { get; set; }
        public string CartridgeName { get; set; }
        public string CartridgeAnalog { get; set; }
        public int Quantity { get; set; }
    }

    public static class CartridgeRefillRepository
    {
        public static IList<CartridgeRefillDraftRow> LoadDraft(SQLiteConnection conn)
        {
            var list = new List<CartridgeRefillDraftRow>();
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    @"SELECT Id, Address, Fio, PrinterInv, PrinterModel, CartridgeName, CartridgeAnalog, Quantity
                      FROM CartridgeRefillDraft ORDER BY Id";
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                        list.Add(ReadDraft(r));
            }

            return list;
        }

        public static void AddDraft(SQLiteConnection conn, CartridgeRefillDraftRow row)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    @"INSERT INTO CartridgeRefillDraft
                      (Address, Fio, PrinterInv, PrinterModel, CartridgeName, CartridgeAnalog, Quantity, AddedAt)
                      VALUES (@a, @f, @inv, @pm, @cn, @ca, @q, @t)";
                cmd.Parameters.AddWithValue("@a", row.Address ?? "");
                cmd.Parameters.AddWithValue("@f", row.Fio ?? "");
                cmd.Parameters.AddWithValue("@inv", row.PrinterInv ?? "");
                cmd.Parameters.AddWithValue("@pm", row.PrinterModel ?? "");
                cmd.Parameters.AddWithValue("@cn", row.CartridgeName ?? "");
                cmd.Parameters.AddWithValue("@ca", row.CartridgeAnalog ?? "");
                cmd.Parameters.AddWithValue("@q", row.Quantity);
                cmd.Parameters.AddWithValue("@t", Now());
                cmd.ExecuteNonQuery();
            }
        }

        public static void DeleteDraft(SQLiteConnection conn, int id)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "DELETE FROM CartridgeRefillDraft WHERE Id=@id";
                cmd.Parameters.AddWithValue("@id", id);
                cmd.ExecuteNonQuery();
            }
        }

        public static void ClearDraft(SQLiteConnection conn)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "DELETE FROM CartridgeRefillDraft";
                cmd.ExecuteNonQuery();
            }
        }

        public static long ArchiveRequest(SQLiteConnection conn, string address, string requestText, int totalQty,
            IList<CartridgeRefillDraftRow> lines)
        {
            long reqId;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    @"INSERT INTO CartridgeRefillRequest (CreatedAt, Address, RequestText, TotalQuantity)
                      VALUES (@t, @a, @txt, @q)";
                cmd.Parameters.AddWithValue("@t", Now());
                cmd.Parameters.AddWithValue("@a", address ?? "");
                cmd.Parameters.AddWithValue("@txt", requestText ?? "");
                cmd.Parameters.AddWithValue("@q", totalQty);
                cmd.ExecuteNonQuery();
                cmd.CommandText = "SELECT last_insert_rowid()";
                cmd.Parameters.Clear();
                reqId = (long)cmd.ExecuteScalar();
            }

            foreach (var line in lines)
            {
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText =
                        @"INSERT INTO CartridgeRefillRequestLine
                          (RequestId, PrinterInv, Quantity, PrinterModel, CartridgeName, CartridgeAnalog, Fio)
                          VALUES (@rid, @inv, @q, @pm, @cn, @ca, @f)";
                    cmd.Parameters.AddWithValue("@rid", reqId);
                    cmd.Parameters.AddWithValue("@inv", line.PrinterInv ?? "");
                    cmd.Parameters.AddWithValue("@q", line.Quantity);
                    cmd.Parameters.AddWithValue("@pm", line.PrinterModel ?? "");
                    cmd.Parameters.AddWithValue("@cn", line.CartridgeName ?? "");
                    cmd.Parameters.AddWithValue("@ca", line.CartridgeAnalog ?? "");
                    cmd.Parameters.AddWithValue("@f", line.Fio ?? "");
                    cmd.ExecuteNonQuery();
                }
            }

            return reqId;
        }

        public static IList<CartridgeRefillRequestSummary> ListArchivedRequests(SQLiteConnection conn)
        {
            var list = new List<CartridgeRefillRequestSummary>();
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    @"SELECT Id, CreatedAt, Address, TotalQuantity
                      FROM CartridgeRefillRequest
                      ORDER BY CreatedAt DESC, Id DESC";
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                        list.Add(new CartridgeRefillRequestSummary
                        {
                            Id = r.GetInt64(0),
                            CreatedAt = r.IsDBNull(1) ? "" : r.GetString(1),
                            Address = r.IsDBNull(2) ? "" : r.GetString(2),
                            TotalQuantity = r.IsDBNull(3) ? 0 : r.GetInt32(3)
                        });
            }

            return list;
        }

        public static CartridgeRefillRequestDetail GetArchivedRequest(SQLiteConnection conn, long requestId)
        {
            CartridgeRefillRequestDetail detail = null;
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    @"SELECT Id, CreatedAt, Address, RequestText, TotalQuantity
                      FROM CartridgeRefillRequest WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", requestId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return null;
                    detail = new CartridgeRefillRequestDetail
                    {
                        Id = r.GetInt64(0),
                        CreatedAt = r.IsDBNull(1) ? "" : r.GetString(1),
                        Address = r.IsDBNull(2) ? "" : r.GetString(2),
                        RequestText = r.IsDBNull(3) ? "" : r.GetString(3),
                        TotalQuantity = r.IsDBNull(4) ? 0 : r.GetInt32(4),
                        Lines = new List<CartridgeRefillArchivedLine>()
                    };
                }
            }

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    @"SELECT PrinterInv, Quantity, PrinterModel, CartridgeName, CartridgeAnalog, Fio
                      FROM CartridgeRefillRequestLine
                      WHERE RequestId = @id
                      ORDER BY Id";
                cmd.Parameters.AddWithValue("@id", requestId);
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                        detail.Lines.Add(new CartridgeRefillArchivedLine
                        {
                            PrinterInv = r.IsDBNull(0) ? "" : r.GetString(0),
                            Quantity = r.IsDBNull(1) ? 0 : r.GetInt32(1),
                            PrinterModel = r.IsDBNull(2) ? "" : r.GetString(2),
                            CartridgeName = r.IsDBNull(3) ? "" : r.GetString(3),
                            CartridgeAnalog = r.IsDBNull(4) ? "" : r.GetString(4),
                            Fio = r.IsDBNull(5) ? "" : r.GetString(5)
                        });
            }

            return detail;
        }

        private static CartridgeRefillDraftRow ReadDraft(SQLiteDataReader r)
        {
            return new CartridgeRefillDraftRow
            {
                Id = r.GetInt32(0),
                Address = r.IsDBNull(1) ? "" : r.GetString(1),
                Fio = r.IsDBNull(2) ? "" : r.GetString(2),
                PrinterInv = r.IsDBNull(3) ? "" : r.GetString(3),
                PrinterModel = r.IsDBNull(4) ? "" : r.GetString(4),
                CartridgeName = r.IsDBNull(5) ? "" : r.GetString(5),
                CartridgeAnalog = r.IsDBNull(6) ? "" : r.GetString(6),
                Quantity = r.IsDBNull(7) ? 0 : r.GetInt32(7)
            };
        }

        private static string Now() =>
            DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    }
}