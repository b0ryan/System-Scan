using System;
using System.Collections.Generic;
using System.Text;

namespace ComputerScan.Admin.Services
{
    public static class CartridgeRefillRequestFormatter
    {
        public static string BuildText(IList<CartridgeRefillDraftRow> lines, out int totalQuantity)
        {
            totalQuantity = 0;
            var order = new List<string>();
            var byInv = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var line in lines)
            {
                var inv = (line.PrinterInv ?? "").Trim();
                var q = line.Quantity;
                if (inv.Length == 0 || q <= 0) continue;
                totalQuantity += q;
                if (!byInv.ContainsKey(inv))
                {
                    order.Add(inv);
                    byInv[inv] = 0;
                }

                byInv[inv] += q;
            }

            var sb = new StringBuilder();
            foreach (var inv in order)
                sb.AppendLine(inv + " - количество " + byInv[inv] + " шт.");

            sb.AppendLine("Итого: " + totalQuantity + " шт.");
            return sb.ToString().TrimEnd();
        }
    }
}