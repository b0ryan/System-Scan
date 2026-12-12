using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Linq;
using ComputerScan.Client.Models;

namespace ComputerScan.Admin.Services
{
    public static class ArmImportValidator
    {
        /// <summary>Проверка одной строки CSV (с учётом других строк того же файла, которые будут применены).</summary>
        public static List<string> ValidateRecord(SQLiteConnection conn, InventoryRecord rec,
            IReadOnlyDictionary<string, InventoryRecord> applyByArmKey)
        {
            var errors = new List<string>();
            if (rec == null || string.IsNullOrWhiteSpace(rec.Fio)) return errors;

            var line = DescribeRow(rec);
            var lineKey = PersonArmIdentity.MakeKeyFromRecord(rec);
            var units = ArmCompositionParser.Parse(rec.ArmComposition);
            if (!HasComputer(units))
                errors.Add(line + " — неполный АРМ: в «Состав АРМ» нет компьютера.");
            if (!HasMonitor(units))
                errors.Add(line + " — неполный АРМ: в «Состав АРМ» нет монитора.");

            foreach (var monInv in GetMonitorInventoryNumbers(units))
            {
                foreach (var other in applyByArmKey)
                {
                    if (string.Equals(other.Key, lineKey, StringComparison.Ordinal)) continue;
                    var otherMons = GetMonitorInventoryNumbers(ArmCompositionParser.Parse(other.Value.ArmComposition));
                    if (otherMons.Contains(monInv, StringComparer.OrdinalIgnoreCase))
                    {
                        errors.Add(line + " — монитор " + monInv + " также указан у «" + other.Value.Fio +
                                   "» в этом файле.");
                    }
                }
            }

            var newMonitors = GetMonitorInventoryNumbers(units);
            int? personId = TryFindActivePersonId(conn, rec);
            var dbMonitors = personId.HasValue
                ? OnArmCompositionHelper.GetOnArmMonitorInventoryNumbers(conn, personId.Value)
                : new List<string>();

            foreach (var removed in dbMonitors.Where(m => !newMonitors.Contains(m, StringComparer.OrdinalIgnoreCase)))
            {
                if (newMonitors.Count == 0)
                    errors.Add(line + " — неполный АРМ: монитор " + removed +
                               " снят с АРМ, но замещающий монитор в составе не указан.");
            }

            foreach (var monInv in newMonitors)
            {
                var ownerPersonId = OnArmCompositionHelper.GetOnArmMonitorOwnerPersonId(conn, monInv);
                if (!ownerPersonId.HasValue || ownerPersonId.Value == personId)
                    continue;

                var ownerKey = PersonArmIdentity.MakeKeyForPerson(conn, ownerPersonId.Value);
                if (!applyByArmKey.TryGetValue(ownerKey, out var donorRec))
                {
                    var ownerFio = GetPersonFio(conn, ownerPersonId.Value);
                    errors.Add(line + " — нельзя передать монитор " + monInv + " сотруднику " + rec.Fio.Trim() +
                               ": у «" + ownerFio + "» в файле нет строки с обновлённым составом АРМ " +
                               "(нужен замещающий монитор у прежнего владельца).");
                    continue;
                }

                var donorMonitors = GetMonitorInventoryNumbers(ArmCompositionParser.Parse(donorRec.ArmComposition));
                if (donorMonitors.Count == 0)
                    errors.Add(DescribeRow(donorRec) + " — неполный АРМ: при передаче монитора " + monInv +
                               " сотруднику " + rec.Fio.Trim() + " у «" + donorRec.Fio + "» в составе не остаётся монитора.");
            }

            return errors;
        }

        private static int? TryFindActivePersonId(SQLiteConnection conn, InventoryRecord rec)
        {
            long personId;
            string lastScan;
            if (PersonImportLookup.TryResolveActivePerson(conn, rec, out personId, out lastScan))
                return (int)personId;
            return null;
        }

        private static string GetPersonFio(SQLiteConnection conn, int personId)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT Fio FROM Person WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", personId);
                var o = cmd.ExecuteScalar();
                return o == null || o == DBNull.Value ? "" : o.ToString();
            }
        }

        private static string DescribeRow(InventoryRecord rec) =>
            "Строка ФИО «" + (rec.Fio ?? "").Trim() + "», дата сбора " + (rec.ScanDate ?? "").Trim();

        private static bool HasComputer(List<ArmUnit> units) =>
            units.Any(u => ReportCharacteristicFormatter.IsComputer(u.EquipmentType));

        private static bool HasMonitor(List<ArmUnit> units) =>
            units.Any(u => ReportCharacteristicFormatter.IsMonitor(u.EquipmentType));

        private static List<string> GetMonitorInventoryNumbers(List<ArmUnit> units)
        {
            return units
                .Where(u => ReportCharacteristicFormatter.IsMonitor(u.EquipmentType))
                .Select(u => (u.InventoryNumber ?? "").Trim())
                .Where(s => s.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }
}