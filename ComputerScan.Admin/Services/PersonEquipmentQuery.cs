using System;
using System.Data;
using System.Data.SQLite;
using ComputerScan.Admin.Data;
using ComputerScan.Admin.Models;

namespace ComputerScan.Admin.Services
{
    public static class PersonEquipmentQuery
    {
        public static DataTable LoadForPerson(string databasePath, int personId)
        {
            var table = new DataTable();
            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    @"SELECT Id, EquipmentType AS ""Тип"",
                             InventoryNumber AS ""Инв. №"",
                             Model AS ""Модель"",
                             Status AS ""Статус""
                      FROM Equipment
                      WHERE PersonId = @id AND Status = @st
                      ORDER BY EquipmentType, InventoryNumber";
                cmd.Parameters.AddWithValue("@st", EquipmentStatuses.OnArm);
                cmd.Parameters.AddWithValue("@id", personId);
                using (var r = cmd.ExecuteReader())
                    table.Load(r);
            }

            if (table.Columns.Contains("Статус"))
            {
                foreach (DataRow row in table.Rows)
                {
                    var code = row["Статус"] as string;
                    row["Статус"] = EquipmentStatusLabels.ToRussian(code);
                }
            }

            return table;
        }

        public static int? FindPersonIdByFio(string databasePath, string fio)
        {
            if (string.IsNullOrWhiteSpace(fio)) return null;
            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT Id FROM Person WHERE Fio = @f LIMIT 1";
                cmd.Parameters.AddWithValue("@f", fio);
                var o = cmd.ExecuteScalar();
                return o == null || o == DBNull.Value ? (int?)null : Convert.ToInt32(o);
            }
        }
    }

    public static class EquipmentStatusLabels
    {
        public static string ToRussian(string status)
        {
            if (string.IsNullOrEmpty(status)) return "";
            switch (status)
            {
                case EquipmentStatuses.OnArm: return "На АРМ";
                case EquipmentStatuses.PendingDisposition: return "Вне состава";
                case EquipmentStatuses.OnWarehouse: return "На складе";
                case EquipmentStatuses.InRepair: return "В ремонте";
                case EquipmentStatuses.WrittenOff: return "Списано";
                default: return status;
            }
        }
    }
}