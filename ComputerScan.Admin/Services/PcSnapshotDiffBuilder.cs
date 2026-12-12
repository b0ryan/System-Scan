using System;
using System.Collections.Generic;
using System.Text;
using ComputerScan.Client.Models;

namespace ComputerScan.Admin.Services
{
    public static class PcSnapshotDiffBuilder
    {
        private static readonly (string Label, Func<InventoryRecord, string> Get)[] Fields =
        {
            ("ОС", r => Join(r.OsName, r.OsVersion, r.Architecture)),
            ("ОЗУ", r => Join(r.RamTotal, r.RamDetails)),
            ("Процессор", r => r.Processor),
            ("Накопители", r => r.Disks),
            ("Видеокарта", r => r.Gpu),
            ("Мониторы (снимок)", r => r.Monitors),
            ("Номер сети ViPNet", r => r.VipNetNetworkId),
            ("Node ID ViPNet", r => r.VipNetNodeId),
            ("Имя узла ViPNet", r => r.VipNetNodeName),
            ("Версия ViPNet", r => r.VipNetVersion),
        };

        public static string Build(InventoryRecord oldRow, InventoryRecord newRow)
        {
            if (newRow == null || oldRow == null) return "";
            var sb = new StringBuilder();
            foreach (var f in Fields)
            {
                var oldVal = Norm(f.Get(oldRow));
                var newVal = Norm(f.Get(newRow));
                if (string.Equals(oldVal, newVal, StringComparison.Ordinal)) continue;
                if (sb.Length > 0) sb.Append("; ");
                sb.Append(f.Label).Append(": ").Append(FormatOldNew(oldVal, newVal));
            }

            return sb.ToString();
        }

        private static string FormatOldNew(string oldVal, string newVal)
        {
            if (oldVal.Length == 0) return newVal;
            if (newVal.Length == 0) return "было «" + oldVal + "»";
            return "«" + oldVal + "» → «" + newVal + "»";
        }

        private static string Norm(string s) => (s ?? "").Trim();

        private static string Join(string a, string b, string c = null)
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(a)) parts.Add(a.Trim());
            if (!string.IsNullOrWhiteSpace(b)) parts.Add(b.Trim());
            if (!string.IsNullOrWhiteSpace(c)) parts.Add(c.Trim());
            return string.Join(" ", parts);
        }
    }
}