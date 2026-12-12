using System;
using System.Collections.Generic;
using System.Data.SQLite;
using ComputerScan.Admin.Models;

namespace ComputerScan.Admin.Services
{
    public static class OnArmCompositionHelper
    {
        public static void GetCompositionFlags(SQLiteConnection conn, int personId, int? exceptEquipmentId,
            out bool hasComputer, out bool hasMonitor)
        {
            hasComputer = false;
            hasMonitor = false;
            foreach (var type in LoadOnArmTypes(conn, personId, exceptEquipmentId))
            {
                if (ReportCharacteristicFormatter.IsComputer(type)) hasComputer = true;
                if (ReportCharacteristicFormatter.IsMonitor(type)) hasMonitor = true;
                if (hasComputer && hasMonitor) break;
            }
        }

        private static IEnumerable<string> LoadOnArmTypes(SQLiteConnection conn, int personId, int? exceptEquipmentId)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = exceptEquipmentId.HasValue
                    ? @"SELECT EquipmentType FROM Equipment
                        WHERE PersonId = @id AND Status = @st AND Id <> @eid"
                    : @"SELECT EquipmentType FROM Equipment
                        WHERE PersonId = @id AND Status = @st";
                cmd.Parameters.AddWithValue("@id", personId);
                cmd.Parameters.AddWithValue("@st", EquipmentStatuses.OnArm);
                if (exceptEquipmentId.HasValue)
                    cmd.Parameters.AddWithValue("@eid", exceptEquipmentId.Value);
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                        yield return r.IsDBNull(0) ? "" : r.GetString(0);
            }
        }

        public static bool IsMonitorOnArmOwnedBy(SQLiteConnection conn, string inventoryNumber, string fio)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    @"SELECT e.EquipmentType FROM Equipment e
                      INNER JOIN Person p ON p.Id = e.PersonId
                      WHERE e.InventoryNumber = @inv AND e.Status = @st AND p.Fio = @f LIMIT 1";
                cmd.Parameters.AddWithValue("@inv", inventoryNumber);
                cmd.Parameters.AddWithValue("@st", EquipmentStatuses.OnArm);
                cmd.Parameters.AddWithValue("@f", fio);
                var o = cmd.ExecuteScalar();
                if (o == null || o == DBNull.Value) return false;
                return ReportCharacteristicFormatter.IsMonitor(o.ToString());
            }
        }

        public static string GetOnArmMonitorOwnerFio(SQLiteConnection conn, string inventoryNumber)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    @"SELECT p.Fio, e.EquipmentType FROM Equipment e
                      INNER JOIN Person p ON p.Id = e.PersonId
                      WHERE e.InventoryNumber = @inv AND e.Status = @st LIMIT 1";
                cmd.Parameters.AddWithValue("@inv", inventoryNumber);
                cmd.Parameters.AddWithValue("@st", EquipmentStatuses.OnArm);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return null;
                    var type = r.IsDBNull(1) ? "" : r.GetString(1);
                    if (!ReportCharacteristicFormatter.IsMonitor(type)) return null;
                    return r.IsDBNull(0) ? null : r.GetString(0);
                }
            }
        }

        public static List<string> GetOnArmMonitorInventoryNumbers(SQLiteConnection conn, string fio)
        {
            var list = new List<string>();
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    @"SELECT e.InventoryNumber, e.EquipmentType FROM Equipment e
                      INNER JOIN Person p ON p.Id = e.PersonId
                      WHERE p.Fio = @f AND e.Status = @st";
                cmd.Parameters.AddWithValue("@f", fio);
                cmd.Parameters.AddWithValue("@st", EquipmentStatuses.OnArm);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        var type = r.IsDBNull(1) ? "" : r.GetString(1);
                        if (ReportCharacteristicFormatter.IsMonitor(type))
                            list.Add(r.GetString(0));
                    }
                }
            }

            return list;
        }
    }
}