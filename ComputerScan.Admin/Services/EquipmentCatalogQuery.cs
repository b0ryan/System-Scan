using System;
using System.Data;
using System.Data.SQLite;
using ComputerScan.Admin.Data;
using ComputerScan.Admin.Models;

namespace ComputerScan.Admin.Services
{
    public static class EquipmentCatalogQuery
    {
        public static DataTable LoadAll(string databasePath, string filter)
        {
            var table = new DataTable();
            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var cmd = conn.CreateCommand())
            {
                var baseSql =
                    @"SELECT e.Id,
                             e.InventoryNumber AS ""Инв. №"",
                             e.EquipmentType AS ""Тип"",
                             CASE
                               WHEN e.Status = @onArm THEN IFNULL(p.Kabinet, '')
                               WHEN e.Status = @wh THEN IFNULL(e.WarehouseName, '')
                               ELSE IFNULL(NULLIF(e.LastArmKabinet, ''), IFNULL(p.Kabinet, ''))
                             END AS ""Кабинет"",
                             CASE
                               WHEN e.Status = @onArm THEN IFNULL(p.Address, '')
                               WHEN e.Status = @wh THEN 'На складе'
                               ELSE IFNULL(NULLIF(e.LastArmAddress, ''), IFNULL(p.Address, ''))
                             END AS ""Адрес"",
                             IFNULL(s.VipNetNodeName, '') AS ""ViPNet Node Name"",
                             CASE e.Status
                               WHEN 'OnArm' THEN 'На АРМ'
                               WHEN 'PendingDisposition' THEN 'Вне состава'
                               WHEN 'OnWarehouse' THEN 'На складе'
                               WHEN 'WrittenOff' THEN 'Списано'
                               ELSE e.Status
                             END AS ""Статус""
                      FROM Equipment e
                      LEFT JOIN Person p ON p.Id = e.PersonId
                      LEFT JOIN ScanSnapshot s ON s.EquipmentId = e.Id";

                if (string.IsNullOrWhiteSpace(filter))
                {
                    cmd.CommandText = baseSql + " ORDER BY e.InventoryNumber COLLATE NOCASE";
                }
                else
                {
                    cmd.CommandText = baseSql + @"
                      WHERE e.InventoryNumber LIKE @f
                         OR IFNULL(p.Fio, '') LIKE @f
                         OR IFNULL(s.VipNetNodeName, '') LIKE @f
                         OR EXISTS (
                             SELECT 1 FROM EquipmentInventoryHistory h
                             WHERE h.EquipmentId = e.Id
                               AND (h.OldInventoryNumber LIKE @f OR h.NewInventoryNumber LIKE @f))
                      ORDER BY e.InventoryNumber COLLATE NOCASE";
                    cmd.Parameters.AddWithValue("@f", "%" + filter.Trim() + "%");
                }

                cmd.Parameters.AddWithValue("@onArm", EquipmentStatuses.OnArm);
                cmd.Parameters.AddWithValue("@wh", EquipmentStatuses.OnWarehouse);
                using (var r = cmd.ExecuteReader())
                    table.Load(r);
            }

            if (table.Columns.Contains("Тип") && table.Columns.Contains("ViPNet Node Name"))
            {
                foreach (DataRow row in table.Rows)
                {
                    if (!ReportCharacteristicFormatter.IsComputer(row["Тип"] as string))
                        row["ViPNet Node Name"] = "";
                }
            }

            return table;
        }
    }
}