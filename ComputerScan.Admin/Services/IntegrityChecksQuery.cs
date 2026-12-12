using System;
using System.Data;
using System.Data.SQLite;
using ComputerScan.Admin.Data;
using ComputerScan.Admin.Models;

namespace ComputerScan.Admin.Services
{
    public static class IntegrityChecksQuery
    {
        private const string SelectColumns =
            @"e.Id,
              @conflictLabel AS ""Тип конфликта"",
              @valueColumn AS ""Значение"",
              e.InventoryNumber AS ""Инв. №"",
              e.EquipmentType AS ""Тип техники"",
              CASE e.Status
                WHEN @onArm THEN 'На АРМ'
                WHEN @pendingDisp THEN 'Вне состава'
                WHEN @wh THEN 'На складе'
                WHEN @writtenOff THEN 'Списано'
                ELSE e.Status
              END AS ""Статус"",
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
              CASE
                WHEN e.Status = @onArm THEN IFNULL(p.Fio, '')
                WHEN e.Status = @wh THEN 'Склад: ' || IFNULL(e.WarehouseName, '')
                WHEN e.Status = @pendingDisp THEN 'Вне состава'
                ELSE IFNULL(NULLIF(p.Fio, ''), 'Вне состава')
              END AS ""Место""";

        public static DataTable LoadConflicts(string databasePath, IntegrityCheckKind kind = IntegrityCheckKind.Both)
        {
            if (string.IsNullOrWhiteSpace(databasePath))
                throw new ArgumentException("Не указан путь к базе данных.");

            var table = new DataTable();
            using (var conn = DatabaseInitializer.Open(databasePath))
            {
                if (kind == IntegrityCheckKind.InventoryNumber || kind == IntegrityCheckKind.Both)
                    AppendQuery(conn, table, BuildInventorySql());
                if (kind == IntegrityCheckKind.VipNetNodeName || kind == IntegrityCheckKind.Both)
                    AppendQuery(conn, table, BuildVipNetSql());
            }

            if (table.Rows.Count == 0)
                return table;

            var view = table.DefaultView;
            view.Sort = "Тип конфликта ASC, Значение ASC, [Инв. №] ASC";
            return view.ToTable();
        }

        private static string BuildInventorySql()
        {
            var invSelect = SelectColumns
                .Replace("@conflictLabel", "'Дубликат инв. №'")
                .Replace("@valueColumn", "e.InventoryNumber");

            return "SELECT " + invSelect + @"
              FROM Equipment e
              LEFT JOIN Person p ON p.Id = e.PersonId
              WHERE e.Status <> @writtenOff
                AND e.InventoryNumber IN (
                    SELECT InventoryNumber
                    FROM Equipment
                    WHERE Status <> @writtenOff
                    GROUP BY InventoryNumber
                    HAVING COUNT(*) > 1)";
        }

        private static string BuildVipNetSql()
        {
            var vipSelect = SelectColumns
                .Replace("@conflictLabel", "'Дубликат ViPNet'")
                .Replace("@valueColumn", "IFNULL(s.VipNetNodeName, '')");

            return "SELECT " + vipSelect + @"
              FROM Equipment e
              INNER JOIN ScanSnapshot s ON s.EquipmentId = e.Id
              LEFT JOIN Person p ON p.Id = e.PersonId
              WHERE e.Status <> @writtenOff
                AND LENGTH(TRIM(IFNULL(s.VipNetNodeName, ''))) > 0
                AND LOWER(TRIM(s.VipNetNodeName)) <> 'не найдено'
                AND LOWER(TRIM(s.VipNetNodeName)) IN (
                    SELECT LOWER(TRIM(s2.VipNetNodeName))
                    FROM ScanSnapshot s2
                    INNER JOIN Equipment e2 ON e2.Id = s2.EquipmentId
                    WHERE e2.Status <> @writtenOff
                      AND LENGTH(TRIM(IFNULL(s2.VipNetNodeName, ''))) > 0
                      AND LOWER(TRIM(s2.VipNetNodeName)) <> 'не найдено'
                    GROUP BY LOWER(TRIM(s2.VipNetNodeName))
                    HAVING COUNT(*) > 1)";
        }

        private static void AppendQuery(SQLiteConnection conn, DataTable table, string sql)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = sql;
                cmd.Parameters.AddWithValue("@onArm", EquipmentStatuses.OnArm);
                cmd.Parameters.AddWithValue("@pendingDisp", EquipmentStatuses.PendingDisposition);
                cmd.Parameters.AddWithValue("@wh", EquipmentStatuses.OnWarehouse);
                cmd.Parameters.AddWithValue("@writtenOff", EquipmentStatuses.WrittenOff);
                using (var r = cmd.ExecuteReader())
                {
                    if (table.Columns.Count == 0)
                        table.Load(r);
                    else
                    {
                        var chunk = new DataTable();
                        chunk.Load(r);
                        foreach (DataRow row in chunk.Rows)
                            table.ImportRow(row);
                    }
                }
            }
        }
    }
}