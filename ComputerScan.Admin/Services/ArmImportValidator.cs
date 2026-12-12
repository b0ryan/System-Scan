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
            IReadOnlyDictionary<string, InventoryRecord> byFio)
        {
            var errors = new List<string>();
            if (rec == null || string.IsNullOrWhiteSpace(rec.Fio)) return errors;

            var line = DescribeRow(rec);
            var units = ArmCompositionParser.Parse(rec.ArmComposition);
            if (!HasComputer(units))
                errors.Add(line + " — неполный АРМ: в «Состав АРМ» нет компьютера.");
            if (!HasMonitor(units))
                errors.Add(line + " — неполный АРМ: в «Состав АРМ» нет монитора.");

            var fio = rec.Fio.Trim();
            foreach (var monInv in GetMonitorInventoryNumbers(units))
            {
                foreach (var other in byFio)
                {
                    if (string.Equals(other.Key, fio, StringComparison.CurrentCultureIgnoreCase)) continue;
                    var otherMons = GetMonitorInventoryNumbers(ArmCompositionParser.Parse(other.Value.ArmComposition));
                    if (otherMons.Contains(monInv, StringComparer.OrdinalIgnoreCase))
                        errors.Add(line + " — монитор " + monInv + " также указан у «" + other.Key + "» в этом файле.");
                }
            }

            var newMonitors = GetMonitorInventoryNumbers(units);
            var dbMonitors = OnArmCompositionHelper.GetOnArmMonitorInventoryNumbers(conn, fio);

            foreach (var removed in dbMonitors.Where(m => !newMonitors.Contains(m, StringComparer.OrdinalIgnoreCase)))
            {
                if (newMonitors.Count == 0)
                    errors.Add(line + " — неполный АРМ: монитор " + removed +
                               " снят с АРМ, но замещающий монитор в составе не указан.");
            }

            foreach (var monInv in newMonitors)
            {
                var currentFio = OnArmCompositionHelper.GetOnArmMonitorOwnerFio(conn, monInv);
                if (string.IsNullOrEmpty(currentFio) ||
                    string.Equals(currentFio, fio, StringComparison.CurrentCultureIgnoreCase))
                    continue;

                if (!byFio.TryGetValue(currentFio, out var donorRec))
                {
                    errors.Add(line + " — нельзя передать монитор " + monInv + " сотруднику " + fio +
                               ": у «" + currentFio + "» в файле нет строки с обновлённым составом АРМ " +
                               "(нужен замещающий монитор у прежнего владельца).");
                    continue;
                }

                var donorMonitors = GetMonitorInventoryNumbers(ArmCompositionParser.Parse(donorRec.ArmComposition));
                if (donorMonitors.Count == 0)
                    errors.Add(DescribeRow(donorRec) + " — неполный АРМ: при передаче монитора " + monInv +
                               " сотруднику " + fio + " у «" + currentFio + "» в составе не остаётся монитора.");
            }

            return errors;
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