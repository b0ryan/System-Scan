using System;
using System.Data;
using System.Data.SQLite;
using ComputerScan.Admin.Data;
using ComputerScan.Admin.Models;

namespace ComputerScan.Admin.Services
{
    public static class EquipmentCatalogQuery
    {
        public static DataTable LoadAll(string databasePath, string filter, bool searchInChangeLog)
        {
            var table = new DataTable();
            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var cmd = conn.CreateCommand())
            {
                const string orderBy = @"
                      ORDER BY
                        CASE
                          WHEN e.Status = @onArm THEN IFNULL(p.Address, '')
                          WHEN e.Status = @wh THEN 'На складе'
                          WHEN e.Status = @repair THEN @repairLabel
                          ELSE IFNULL(NULLIF(e.LastArmAddress, ''), IFNULL(p.Address, ''))
                        END COLLATE NOCASE,
                        CASE
                          WHEN e.Status = @onArm THEN IFNULL(p.Kabinet, '')
                          WHEN e.Status = @wh THEN IFNULL(e.WarehouseName, '')
                          WHEN e.Status = @repair THEN @repairLabel
                          ELSE IFNULL(NULLIF(e.LastArmKabinet, ''), IFNULL(p.Kabinet, ''))
                        END COLLATE NOCASE,
                        CASE WHEN e.Status = @onArm THEN IFNULL(p.Fio, '') ELSE '' END COLLATE NOCASE,
                        e.InventoryNumber COLLATE NOCASE";

                var baseSql =
                    @"SELECT e.Id,
                             e.InventoryNumber AS ""Инв. №"",
                             CASE WHEN e.Status = @onArm THEN IFNULL(p.Fio, '') ELSE '' END AS ""ФИО"",
                             CASE
                               WHEN e.Status = @onArm THEN IFNULL(p.Kabinet, '')
                               WHEN e.Status = @wh THEN IFNULL(e.WarehouseName, '')
                               ELSE IFNULL(NULLIF(e.LastArmKabinet, ''), IFNULL(p.Kabinet, ''))
                             END AS ""Кабинет"",
                             CASE
                               WHEN e.Status = @onArm THEN IFNULL(p.Address, '')
                               WHEN e.Status = @wh THEN 'На складе'
                               WHEN e.Status = @repair THEN @repairLabel
                               ELSE IFNULL(NULLIF(e.LastArmAddress, ''), IFNULL(p.Address, ''))
                             END AS ""Адрес"",
                             e.EquipmentType AS ""Тип"",
                             '' AS ""Модель"",
                             IFNULL(s.VipNetNodeName, '') AS ""ViPNet Node Name"",
                             IFNULL(e.Model, '') AS ""__equipModel"",
                             IFNULL(e.SnapshotDetail, '') AS ""__snapDetail"",
                             CASE e.Status
                               WHEN 'OnArm' THEN 'На АРМ'
                               WHEN 'PendingDisposition' THEN 'Вне состава'
                               WHEN 'OnWarehouse' THEN 'На складе'
                               WHEN 'InRepair' THEN 'В ремонте'
                               WHEN 'WrittenOff' THEN 'Списано'
                               ELSE e.Status
                             END AS ""Статус""
                      FROM Equipment e
                      LEFT JOIN Person p ON p.Id = e.PersonId
                      LEFT JOIN ScanSnapshot s ON s.EquipmentId = e.Id";

                if (string.IsNullOrWhiteSpace(filter))
                {
                    cmd.CommandText = baseSql + orderBy;
                }
                else
                {
                    var fioOnArm = "e.Status = @onArm AND " + MainListSearchSql.FioWordMatch("IFNULL(p.Fio, '')");
                    var where = @"
                      WHERE e.InventoryNumber LIKE @f
                         OR IFNULL(s.VipNetNodeName, '') LIKE @f
                         OR (" + fioOnArm + @")";
                    if (searchInChangeLog)
                    {
                        where += @"
                         OR EXISTS (
                             SELECT 1 FROM EquipmentInventoryHistory h
                             WHERE h.EquipmentId = e.Id
                               AND (h.OldInventoryNumber LIKE @f OR h.NewInventoryNumber LIKE @f))
                         OR EXISTS (
                             SELECT 1 FROM EquipmentMovementLog m
                             WHERE m.EquipmentId = e.Id
                               AND (m.InventoryNumber LIKE @f
                                    OR m.FromText LIKE @f
                                    OR m.ToText LIKE @f
                                    OR IFNULL(m.Details, '') LIKE @f))";
                    }

                    cmd.CommandText = baseSql + where + orderBy;
                    MainListSearchSql.BindFioAndContainsFilter(cmd, filter);
                }

                cmd.Parameters.AddWithValue("@onArm", EquipmentStatuses.OnArm);
                cmd.Parameters.AddWithValue("@wh", EquipmentStatuses.OnWarehouse);
                cmd.Parameters.AddWithValue("@repair", EquipmentStatuses.InRepair);
                cmd.Parameters.AddWithValue("@repairLabel", EquipmentRepairService.RepairLocationLabel);
                using (var r = cmd.ExecuteReader())
                    table.Load(r);
            }

            if (table.Columns.Contains("Тип"))
            {
                foreach (DataRow row in table.Rows)
                {
                    var type = row["Тип"] as string;
                    if (table.Columns.Contains("Модель"))
                    {
                        row["Модель"] = ReportCharacteristicFormatter.CatalogDisplayModel(
                            type,
                            row.Table.Columns.Contains("__equipModel") ? row["__equipModel"] as string : "",
                            row.Table.Columns.Contains("__snapDetail") ? row["__snapDetail"] as string : "");
                    }

                    if (table.Columns.Contains("ViPNet Node Name") &&
                        !ReportCharacteristicFormatter.IsComputer(type))
                        row["ViPNet Node Name"] = "";
                }
            }

            if (table.Columns.Contains("__equipModel"))
                table.Columns.Remove("__equipModel");
            if (table.Columns.Contains("__snapDetail"))
                table.Columns.Remove("__snapDetail");

            return table;
        }
    }
}