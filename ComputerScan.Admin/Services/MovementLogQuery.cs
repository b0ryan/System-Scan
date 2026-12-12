using System;
using System.Data;
using System.Data.SQLite;
using ComputerScan.Admin.Data;

namespace ComputerScan.Admin.Services
{
    public static class MovementLogQuery
    {
        public static DataTable LoadForPerson(string databasePath, int personId)
        {
            var table = new DataTable();
            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    @"SELECT m.ChangedAt AS ""Дата"",
                             CASE m.Source WHEN 'Import' THEN 'Импорт' WHEN 'Admin' THEN 'Админ' ELSE m.Source END AS ""Источник"",
                             m.EquipmentTypeLabel AS ""Тип техники"",
                             m.InventoryNumber AS ""Инв. №"",
                             m.FromText AS ""Откуда"",
                             m.ToText AS ""Куда"",
                             m.Details AS ""Детали""
                      FROM EquipmentMovementLog m
                      WHERE m.FromPersonId = @id OR m.ToPersonId = @id
                         OR m.EquipmentId IN (SELECT Id FROM Equipment WHERE PersonId = @id)
                      ORDER BY m.Id DESC
                      LIMIT 300";
                cmd.Parameters.AddWithValue("@id", personId);
                using (var r = cmd.ExecuteReader())
                    table.Load(r);
            }

            return table;
        }

        public static DataTable LoadForEquipment(string databasePath, int equipmentId)
        {
            var table = new DataTable();
            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    @"SELECT m.ChangedAt AS ""Дата"",
                             CASE m.Source WHEN 'Import' THEN 'Импорт' WHEN 'Admin' THEN 'Админ' ELSE m.Source END AS ""Источник"",
                             m.EquipmentTypeLabel AS ""Тип техники"",
                             m.InventoryNumber AS ""Инв. №"",
                             m.FromText AS ""Откуда"",
                             m.ToText AS ""Куда"",
                             m.Details AS ""Детали""
                      FROM EquipmentMovementLog m
                      WHERE m.EquipmentId = @id
                         OR m.InventoryNumber IN (
                             SELECT InventoryNumber FROM Equipment WHERE Id = @id
                             UNION
                             SELECT OldInventoryNumber FROM EquipmentInventoryHistory WHERE EquipmentId = @id
                             UNION
                             SELECT NewInventoryNumber FROM EquipmentInventoryHistory WHERE EquipmentId = @id)
                      ORDER BY m.Id DESC
                      LIMIT 300";
                cmd.Parameters.AddWithValue("@id", equipmentId);
                using (var r = cmd.ExecuteReader())
                    table.Load(r);
            }

            return table;
        }
    }
}