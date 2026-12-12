using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using ComputerScan.Client.Models;

namespace ComputerScan.Client.Services
{
    /// <summary>
    /// Суффиксы -1 (ПК) и -2 (монитор) — только если у компьютера и монитора совпадает базовый инв. №.
    /// </summary>
    public static class ArmInventoryHelper
    {
        private static readonly Regex SuffixPattern = new Regex(@"-\d+$", RegexOptions.Compiled);

        public static void ApplyStandardSuffixes(IList<ArmUnit> units)
        {
            if (units == null) return;

            ArmUnit pcUnit = null;
            ArmUnit monUnit = null;
            string pcBase = null;
            string monBase = null;

            foreach (var u in units)
            {
                if (u == null) continue;
                var inv = (u.InventoryNumber ?? "").Trim();
                if (inv.Length == 0) continue;
                var tp = u.EquipmentType ?? "";
                if (tp.IndexOf("компьютер", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    pcUnit = u;
                    pcBase = StripSuffix(inv);
                }
                else if (tp.IndexOf("монитор", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    monUnit = u;
                    monBase = StripSuffix(inv);
                }
            }

            if (pcUnit == null || monUnit == null || string.IsNullOrEmpty(pcBase) || string.IsNullOrEmpty(monBase))
                return;
            if (!string.Equals(pcBase, monBase, StringComparison.OrdinalIgnoreCase))
                return;

            pcUnit.InventoryNumber = EnsureSuffix(pcUnit.InventoryNumber, pcBase, "-1");
            monUnit.InventoryNumber = EnsureSuffix(monUnit.InventoryNumber, monBase, "-2");
        }

        private static string StripSuffix(string inventoryNumber) =>
            SuffixPattern.Replace((inventoryNumber ?? "").Trim(), "");

        private static string EnsureSuffix(string current, string baseInv, string suffix)
        {
            var cur = (current ?? "").Trim();
            if (cur.Length == 0) return baseInv + suffix;
            if (SuffixPattern.IsMatch(cur)) return cur;
            return baseInv + suffix;
        }

        public static string FindInventoryForType(IEnumerable<ArmUnit> units, string typeSubstring)
        {
            if (units == null) return "";
            foreach (var u in units)
            {
                if (u?.EquipmentType == null) continue;
                if (u.EquipmentType.IndexOf(typeSubstring, StringComparison.OrdinalIgnoreCase) >= 0)
                    return (u.InventoryNumber ?? "").Trim();
            }
            return "";
        }

        public static string FindPrinterInventory(IEnumerable<ArmUnit> units)
        {
            if (units == null) return "";
            foreach (var u in units)
            {
                if (u?.EquipmentType == null) continue;
                var tp = u.EquipmentType;
                var isPrinter = tp.IndexOf("принтер", StringComparison.OrdinalIgnoreCase) >= 0;
                var isMfp = tp.IndexOf("мфу", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!isPrinter && !isMfp) continue;
                return (u.InventoryNumber ?? "").Trim();
            }
            return "";
        }
    }
}