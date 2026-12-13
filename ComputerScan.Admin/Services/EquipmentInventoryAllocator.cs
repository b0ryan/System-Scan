using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ComputerScan.Admin.Services
{
    /// <summary>
    /// Уникальный инв. № в БД; при коллизии — суффиксы -1 (ПК), -2 (монитор), -1…-n (принтеры/МФУ и прочее).
    /// </summary>
    public static class EquipmentInventoryAllocator
    {
        private static readonly Regex SuffixPattern = new Regex(@"-\d+$", RegexOptions.Compiled);

        public static string StripNumericSuffix(string inventoryNumber) =>
            SuffixPattern.Replace((inventoryNumber ?? "").Trim(), "");

        public static string Allocate(string requestedInventory, string equipmentType, Func<string, bool> isTaken)
        {
            var req = (requestedInventory ?? "").Trim();
            if (req.Length == 0) return req;
            if (isTaken == null) throw new ArgumentNullException(nameof(isTaken));
            if (!isTaken(req)) return req;

            var baseInv = StripNumericSuffix(req);
            foreach (var candidate in EnumerateCandidates(baseInv, equipmentType))
            {
                if (!isTaken(candidate)) return candidate;
            }

            throw new InvalidOperationException(
                "Не удалось подобрать уникальный инв. № для «" + req + "» (тип «" + (equipmentType ?? "") + "»).");
        }

        private static IEnumerable<string> EnumerateCandidates(string baseInv, string equipmentType)
        {
            if (baseInv.Length == 0) yield break;

            var skipped = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (ReportCharacteristicFormatter.IsComputer(equipmentType))
            {
                var c = baseInv + "-1";
                skipped.Add(c);
                yield return c;
            }
            else if (ReportCharacteristicFormatter.IsMonitor(equipmentType))
            {
                var c = baseInv + "-2";
                skipped.Add(c);
                yield return c;
            }

            for (var n = 1; n < 1000; n++)
            {
                var c = baseInv + "-" + n;
                if (skipped.Contains(c)) continue;
                yield return c;
            }
        }
    }
}