using System;
using System.Data;
using System.Data.SQLite;
using System.Text;
using ComputerScan.Admin.Data;

namespace ComputerScan.Admin.Services
{
    public static class IncompleteArmQuery
    {
        public static DataTable LoadAll(string databasePath)
        {
            var table = new DataTable();
            table.Columns.Add("ФИО", typeof(string));
            table.Columns.Add("Кабинет", typeof(string));
            table.Columns.Add("Адрес", typeof(string));
            table.Columns.Add("Проблема", typeof(string));
            table.Columns.Add("Техника на АРМ", typeof(string));

            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    @"SELECT p.Id, p.Fio, p.Kabinet, p.Address FROM Person p
                      WHERE EXISTS (SELECT 1 FROM Equipment e WHERE e.PersonId = p.Id AND e.Status = 'OnArm')
                      ORDER BY p.Fio COLLATE NOCASE";
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        var personId = r.GetInt32(0);
                        var fio = r.GetString(1);
                        var kab = r.IsDBNull(2) ? "" : r.GetString(2);
                        var addr = r.IsDBNull(3) ? "" : r.GetString(3);
                        OnArmCompositionHelper.GetCompositionFlags(conn, personId, null, out var hasPc, out var hasMon);
                        if (hasPc && hasMon) continue;

                        var problem = BuildProblem(hasPc, hasMon);
                        var items = ListOnArmSummary(conn, personId);
                        table.Rows.Add(fio, kab, addr, problem, items);
                    }
                }
            }

            return table;
        }

        public static int Count(string databasePath) => LoadAll(databasePath).Rows.Count;

        private static string BuildProblem(bool hasPc, bool hasMon)
        {
            if (!hasPc && !hasMon) return "Нет компьютера и монитора на АРМ";
            if (!hasPc) return "Нет компьютера на АРМ";
            return "Нет монитора на АРМ";
        }

        private static string ListOnArmSummary(SQLiteConnection conn, int personId)
        {
            var sb = new StringBuilder();
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    @"SELECT EquipmentType, InventoryNumber FROM Equipment
                      WHERE PersonId = @id AND Status = 'OnArm'
                      ORDER BY EquipmentType, InventoryNumber";
                cmd.Parameters.AddWithValue("@id", personId);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        if (sb.Length > 0) sb.Append("; ");
                        sb.Append(r.GetString(0)).Append(' ').Append(r.GetString(1));
                    }
                }
            }

            return sb.ToString();
        }
    }
}