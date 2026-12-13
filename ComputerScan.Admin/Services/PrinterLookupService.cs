using System;
using System.Collections.Generic;
using System.Data.SQLite;
using ComputerScan.Admin.Data;
using ComputerScan.Admin.Models;

namespace ComputerScan.Admin.Services
{
    public sealed class PrinterPick
    {
        public string InventoryNumber { get; set; }
        public string Model { get; set; }
        public string EquipmentType { get; set; }
        public string PersonFio { get; set; }
        public string Address { get; set; }
        public string Display => InventoryNumber + " — " + (Model ?? "") + " (" + (PersonFio ?? "") + ")";
    }

    public static class PrinterLookupService
    {
        public static IList<PrinterPick> FindPrintersByFio(string databasePath, string fio, string address)
        {
            var list = new List<PrinterPick>();
            var f = (fio ?? "").Trim();
            if (f.Length == 0) return list;
            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    @"SELECT e.InventoryNumber, e.Model, e.EquipmentType, p.Fio, p.Address
                      FROM Equipment e
                      INNER JOIN Person p ON p.Id = e.PersonId
                      WHERE e.Status = @st AND p.Fio LIKE @f ESCAPE '\'
                        AND (@addr = '' OR p.Address = @addr COLLATE NOCASE)";
                cmd.Parameters.AddWithValue("@st", EquipmentStatuses.OnArm);
                cmd.Parameters.AddWithValue("@f", EscapeLike(f) + "%");
                cmd.Parameters.AddWithValue("@addr", (address ?? "").Trim());
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                    {
                        var tp = r.IsDBNull(2) ? "" : r.GetString(2);
                        if (!ReportCharacteristicFormatter.IsPrintDevice(tp)) continue;
                        list.Add(new PrinterPick
                        {
                            InventoryNumber = r.IsDBNull(0) ? "" : r.GetString(0),
                            Model = r.IsDBNull(1) ? "" : r.GetString(1),
                            EquipmentType = tp,
                            PersonFio = r.IsDBNull(3) ? "" : r.GetString(3),
                            Address = r.IsDBNull(4) ? "" : r.GetString(4)
                        });
                    }
            }

            return list;
        }

        private static string EscapeLike(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");
        }

        public static PrinterPick FindPrinterByInventory(string databasePath, string inventoryNumber)
        {
            var inv = (inventoryNumber ?? "").Trim();
            if (inv.Length == 0) return null;
            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    @"SELECT e.InventoryNumber, e.Model, e.EquipmentType, p.Fio, p.Address
                      FROM Equipment e
                      LEFT JOIN Person p ON p.Id = e.PersonId
                      WHERE e.InventoryNumber = @inv LIMIT 1";
                cmd.Parameters.AddWithValue("@inv", inv);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return null;
                    var tp = r.IsDBNull(2) ? "" : r.GetString(2);
                    if (!ReportCharacteristicFormatter.IsPrintDevice(tp)) return null;
                    return new PrinterPick
                    {
                        InventoryNumber = r.IsDBNull(0) ? "" : r.GetString(0),
                        Model = r.IsDBNull(1) ? "" : r.GetString(1),
                        EquipmentType = tp,
                        PersonFio = r.IsDBNull(3) ? "" : r.GetString(3),
                        Address = r.IsDBNull(4) ? "" : r.GetString(4)
                    };
                }
            }
        }
    }
}