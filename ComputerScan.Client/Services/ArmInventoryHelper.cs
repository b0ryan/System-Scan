using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using ComputerScan.Client.Models;

namespace ComputerScan.Client.Services
{
    /// <summary>
    /// Один базовый инв. № на АРМ: компьютер — суффикс -1, монитор — -2 (если суффикс не введён вручную).
    /// </summary>
    public static class ArmInventoryHelper
    {
        private static readonly Regex SuffixPattern = new Regex(@"-\d+$", RegexOptions.Compiled);

        public static string ApplySuffixIfNeeded(string equipmentType, string inventoryNumber)
        {
            var inv = (inventoryNumber ?? "").Trim();
            if (inv.Length == 0) return inv;
            if (SuffixPattern.IsMatch(inv)) return inv;

            var tp = equipmentType ?? "";
            if (tp.IndexOf("компьютер", StringComparison.OrdinalIgnoreCase) >= 0)
                return inv + "-1";
            if (tp.IndexOf("монитор", StringComparison.OrdinalIgnoreCase) >= 0)
                return inv + "-2";
            return inv;
        }

        public static void ApplyStandardSuffixes(IList<ArmUnit> units)
        {
            if (units == null) return;
            foreach (var u in units)
            {
                if (u == null) continue;
                u.InventoryNumber = ApplySuffixIfNeeded(u.EquipmentType, u.InventoryNumber);
            }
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
    }
}