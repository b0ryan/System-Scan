using System.Collections.Generic;
using System.Linq;
using ComputerScan.Client.Models;

namespace ComputerScan.Admin.Services
{
    public static class ArmCompositionParser
    {
        public static List<ArmUnit> Parse(string armComposition)
        {
            var list = new List<ArmUnit>();
            if (string.IsNullOrWhiteSpace(armComposition)) return list;

            var chunks = armComposition.Split(new[] { " || " }, System.StringSplitOptions.None);
            foreach (var chunk in chunks)
            {
                var t = chunk.Trim();
                if (t.Length == 0) continue;
                var parts = t.Split('|');
                if (parts.Length < 2) continue;
                var type = parts[0].Trim();
                var inv = parts[1].Trim();
                if (type.Length == 0 || inv.Length == 0) continue;
                var model = parts.Length >= 3 ? parts[2].Trim() : "";
                var comment = parts.Length >= 4 ? string.Join("|", parts.Skip(3)).Trim() : "";
                list.Add(new ArmUnit
                {
                    EquipmentType = type,
                    InventoryNumber = inv,
                    Model = model,
                    Comment = comment
                });
            }
            return list;
        }
    }
}