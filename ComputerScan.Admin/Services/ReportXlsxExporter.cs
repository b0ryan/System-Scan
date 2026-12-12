using System;
using System.Data;
using System.IO;
using ClosedXML.Excel;
using ComputerScan.Admin.Models;

namespace ComputerScan.Admin.Services
{
    public static class ReportXlsxExporter
    {
        public static void Export(DataTable table, string filePath, string sheetName, ReportTemplate template)
        {
            if (table == null) throw new ArgumentNullException(nameof(table));
            if (string.IsNullOrWhiteSpace(filePath)) throw new ArgumentException("Не указан файл.");

            var dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            using (var book = new XLWorkbook())
            {
                var name = string.IsNullOrWhiteSpace(sheetName) ? "Отчёт" : SanitizeSheetName(sheetName);
                var ws = book.Worksheets.Add(name);

                for (var c = 0; c < table.Columns.Count; c++)
                    ws.Cell(1, c + 1).Value = table.Columns[c].ColumnName;

                var header = ws.Range(1, 1, 1, Math.Max(1, table.Columns.Count));
                header.Style.Font.Bold = true;

                for (var r = 0; r < table.Rows.Count; r++)
                {
                    for (var c = 0; c < table.Columns.Count; c++)
                    {
                        var val = table.Rows[r][c];
                        ws.Cell(r + 2, c + 1).Value = val == DBNull.Value ? "" : val.ToString();
                    }
                }

                if (table.Columns.Count > 0)
                {
                    if (template?.ColumnWidths != null && template.ColumnWidths.Length > 0)
                    {
                        for (var i = 0; i < template.ColumnWidths.Length && i < table.Columns.Count; i++)
                        {
                            if (template.ColumnWidths[i] > 0)
                                ws.Column(i + 1).Width = template.ColumnWidths[i];
                        }
                    }
                    else
                    {
                        ws.Columns(1, table.Columns.Count).AdjustToContents(1, Math.Min(table.Rows.Count + 1, 500));
                    }
                }

                ws.SheetView.FreezeRows(1);
                book.SaveAs(filePath);
            }
        }

        private static string SanitizeSheetName(string name)
        {
            var n = name;
            foreach (var ch in new[] { '\\', '/', '*', '?', ':', '[', ']' })
                n = n.Replace(ch, ' ');
            if (n.Length > 31) n = n.Substring(0, 31);
            return string.IsNullOrWhiteSpace(n) ? "Отчёт" : n;
        }
    }
}