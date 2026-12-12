using System.Collections.Generic;
using System.Text;
using ComputerScan.Client.Models;

namespace ComputerScan.Client.Services
{
    public static class ArmCompositionFormatter
    {
        public static string Format(IEnumerable<ArmUnit> units)
        {
            var parts = new List<string>();
            foreach (var u in units)
            {
                if (string.IsNullOrWhiteSpace(u?.EquipmentType)) continue;
                var inv = u.InventoryNumber ?? string.Empty;
                var model = u.Model ?? string.Empty;
                parts.Add(u.EquipmentType.Trim() + " | " + inv.Trim() + " | " + model.Trim());
            }
            return string.Join(" || ", parts);
        }
    }
}