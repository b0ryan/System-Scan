using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SQLite;
using ComputerScan.Admin.Models;

namespace ComputerScan.Admin.Services
{
    public static class ChangeLogHumanizer
    {
        private const string FieldInventory = "Инвентарный номер";
        private const string FieldModel = "Модель";
        private const string FieldCharacteristic = "Характеристика";
        private const string CreatedComment = "Заведена техника";

        public static DataTable ToDisplayTable(SQLiteConnection conn, DataTable raw)
        {
            var table = new DataTable();
            table.Columns.Add("Дата", typeof(string));
            table.Columns.Add("Источник", typeof(string));
            table.Columns.Add("Тип техники", typeof(string));
            table.Columns.Add("Поле", typeof(string));
            table.Columns.Add("Было", typeof(string));
            table.Columns.Add("Стало", typeof(string));
            table.Columns.Add("Комментарий", typeof(string));

            var personNames = new Dictionary<long, string>();
            foreach (DataRow row in raw.Rows)
            {
                var entityType = Convert.ToString(row["EntityType"]);
                var field = Convert.ToString(row["FieldName"]);
                var oldVal = Convert.ToString(row["OldValue"]);
                var newVal = Convert.ToString(row["NewValue"]);
                var comment = Convert.ToString(row["Comment"]);
                var equipmentType = Convert.ToString(row["EquipmentType"]);

                FormatFieldAndValues(conn, field, ref oldVal, ref newVal, ref comment, personNames);

                table.Rows.Add(
                    row["ChangedAt"],
                    FormatSource(Convert.ToString(row["Source"])),
                    FormatEquipmentKind(entityType, equipmentType),
                    FormatFieldName(field),
                    oldVal ?? "",
                    newVal ?? "",
                    comment ?? "");
            }

            return table;
        }

        private static string FormatSource(string source)
        {
            if (string.Equals(source, "Import", StringComparison.OrdinalIgnoreCase)) return "Импорт";
            if (string.Equals(source, "Admin", StringComparison.OrdinalIgnoreCase)) return "Админ";
            return source ?? "";
        }

        private static string FormatEquipmentKind(string entityType, string equipmentType)
        {
            if (!string.Equals(entityType, "Equipment", StringComparison.OrdinalIgnoreCase))
                return string.Equals(entityType, "Person", StringComparison.OrdinalIgnoreCase) ? "Сотрудник" : entityType ?? "";

            if (string.IsNullOrWhiteSpace(equipmentType)) return "Техника";

            if (equipmentType.IndexOf("компьютер", StringComparison.CurrentCultureIgnoreCase) >= 0)
                return "Компьютер";
            if (equipmentType.IndexOf("монитор", StringComparison.CurrentCultureIgnoreCase) >= 0)
                return "Монитор";
            if (equipmentType.IndexOf("мфу", StringComparison.CurrentCultureIgnoreCase) >= 0)
                return "МФУ";
            if (equipmentType.IndexOf("принтер", StringComparison.CurrentCultureIgnoreCase) >= 0)
                return "Принтер";

            return equipmentType.Trim();
        }

        private static string FormatFieldName(string field)
        {
            if (string.IsNullOrEmpty(field)) return FieldCharacteristic;

            if (string.Equals(field, "Created", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(field, "InventoryNumber", StringComparison.OrdinalIgnoreCase))
                return FieldInventory;

            if (string.Equals(field, "Model", StringComparison.OrdinalIgnoreCase))
                return FieldModel;

            return FieldCharacteristic;
        }

        private static void FormatFieldAndValues(SQLiteConnection conn, string field, ref string oldVal, ref string newVal,
            ref string comment, Dictionary<long, string> personNames)
        {
            if (string.Equals(field, "Created", StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(comment))
                    comment = CreatedComment;
                return;
            }

            if (string.Equals(field, "Model", StringComparison.OrdinalIgnoreCase))
                return;

            if (string.Equals(field, "PersonId", StringComparison.OrdinalIgnoreCase))
            {
                oldVal = FormatPersonRef(conn, oldVal, personNames);
                newVal = FormatPersonRef(conn, newVal, personNames);
                return;
            }

            if (string.Equals(field, "Status", StringComparison.OrdinalIgnoreCase))
            {
                oldVal = FormatStatus(oldVal);
                newVal = FormatStatus(newVal);
                return;
            }

            if (string.Equals(field, "EquipmentType", StringComparison.OrdinalIgnoreCase))
                return;
        }

        private static string FormatPersonRef(SQLiteConnection conn, string value, Dictionary<long, string> cache)
        {
            if (string.IsNullOrWhiteSpace(value)) return "не на АРМ";
            if (!long.TryParse(value.Trim(), out var id)) return value;

            if (cache.TryGetValue(id, out var name)) return name;

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT Fio FROM Person WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", id);
                var o = cmd.ExecuteScalar();
                name = o == null || o == DBNull.Value ? "сотрудник #" + id : o.ToString();
            }

            cache[id] = name;
            return name;
        }

        private static string FormatStatus(string status)
        {
            if (string.IsNullOrWhiteSpace(status)) return "";
            switch (status.Trim())
            {
                case EquipmentStatuses.OnArm: return "На АРМ";
                case EquipmentStatuses.PendingDisposition: return "Вне состава АРМ";
                case EquipmentStatuses.OnWarehouse: return "На складе";
                case EquipmentStatuses.InRepair: return "В ремонте";
                case EquipmentStatuses.WrittenOff: return "Списано";
                default: return status;
            }
        }
    }
}