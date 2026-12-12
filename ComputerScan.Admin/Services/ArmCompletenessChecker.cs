using System.Collections.Generic;
using System.Data.SQLite;
using ComputerScan.Admin.Data;

namespace ComputerScan.Admin.Services
{
    public static class ArmCompletenessChecker
    {
        public static List<string> ValidateEquipmentMove(string databasePath, int equipmentId, int fromPersonId,
            int toPersonId)
        {
            var messages = new List<string>();
            if (fromPersonId == toPersonId) return messages;

            var item = EquipmentAdminService.Load(databasePath, equipmentId);
            if (item == null)
            {
                messages.Add("Техника не найдена.");
                return messages;
            }

            using (var conn = DatabaseInitializer.Open(databasePath))
            {
                var fromFio = GetFio(conn, fromPersonId);
                var toFio = GetFio(conn, toPersonId);
                AppendRemovalIssues(conn, fromPersonId, equipmentId, fromFio, messages);
                if (!ReportCharacteristicFormatter.IsComputer(item.EquipmentType) &&
                    !ReportCharacteristicFormatter.IsMonitor(item.EquipmentType))
                    return messages;

                AppendRecipientIssues(conn, toPersonId, item, toFio, messages);
            }

            return messages;
        }

        public static List<string> ValidateRemovalFromPerson(string databasePath, int equipmentId, int fromPersonId)
        {
            var messages = new List<string>();
            var item = EquipmentAdminService.Load(databasePath, equipmentId);
            if (item == null)
            {
                messages.Add("Техника не найдена.");
                return messages;
            }

            if (!ReportCharacteristicFormatter.IsComputer(item.EquipmentType) &&
                !ReportCharacteristicFormatter.IsMonitor(item.EquipmentType))
                return messages;

            using (var conn = DatabaseInitializer.Open(databasePath))
                AppendRemovalIssues(conn, fromPersonId, equipmentId, GetFio(conn, fromPersonId), messages);

            return messages;
        }

        private static void AppendRemovalIssues(SQLiteConnection conn, int personId, int removedEquipId, string fio,
            List<string> messages)
        {
            OnArmCompositionHelper.GetCompositionFlags(conn, personId, removedEquipId, out var hasPc, out var hasMon);
            if (hasPc && hasMon) return;

            var detail = !hasPc && !hasMon
                ? "не останется ни компьютера, ни монитора"
                : !hasPc
                    ? "не останется компьютера"
                    : "не останется монитора";
            messages.Add("У «" + fio + "» после операции " + detail + " — неполноценный АРМ.");
        }

        private static void AppendRecipientIssues(SQLiteConnection conn, int personId, EquipmentAdminRow item,
            string fio, List<string> messages)
        {
            OnArmCompositionHelper.GetCompositionFlags(conn, personId, null, out var hasPc, out var hasMon);
            if (ReportCharacteristicFormatter.IsComputer(item.EquipmentType)) hasPc = true;
            if (ReportCharacteristicFormatter.IsMonitor(item.EquipmentType)) hasMon = true;

            if (hasPc && hasMon) return;

            var detail = !hasPc && !hasMon
                ? "не будет ни компьютера, ни монитора"
                : !hasPc
                    ? "не будет компьютера"
                    : "не будет монитора";
            messages.Add("У «" + fio + "» после перестановки " + detail + " — неполноценный АРМ.");
        }

        private static string GetFio(SQLiteConnection conn, int personId)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT Fio FROM Person WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", personId);
                var o = cmd.ExecuteScalar();
                return o == null || o == System.DBNull.Value ? "?" : o.ToString();
            }
        }
    }
}