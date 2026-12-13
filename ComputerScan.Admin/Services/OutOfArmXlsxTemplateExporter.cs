using System;
using System.Collections.Generic;
using System.Linq;
using ClosedXML.Excel;
using ComputerScan.Admin.Data;

namespace ComputerScan.Admin.Services
{
    public static class OutOfArmXlsxTemplateExporter
    {
        public static void Export(string databasePath, string filePath)
        {
            IList<string> types;
            IList<string> addresses;
            IList<string> warehouses;
            using (var conn = DatabaseInitializer.Open(databasePath))
            {
                types = ReferenceItemRepository.GetValues(conn, ReferenceListNames.EquipmentType);
                addresses = ReferenceItemRepository.GetValues(conn, ReferenceListNames.Address);
                warehouses = ReferenceItemRepository.GetValues(conn, ReferenceListNames.Warehouse);
            }

            using (var book = new XLWorkbook())
            {
                var lists = book.Worksheets.Add(OutOfArmXlsxColumns.SheetListsName);
                lists.Visibility = XLWorksheetVisibility.VeryHidden;
                WriteListColumn(lists, 1, types);
                WriteListColumn(lists, 2, addresses);
                WriteListColumn(lists, 3, warehouses);

                var ws = book.Worksheets.Add(OutOfArmXlsxColumns.SheetImportName);
                for (var c = 0; c < OutOfArmXlsxColumns.Headers.Length; c++)
                {
                    var cell = ws.Cell(1, c + 1);
                    cell.Value = OutOfArmXlsxColumns.Headers[c];
                    cell.Style.Font.Bold = true;
                }

                ws.Columns().AdjustToContents(1, 1, 12, 60);

                var lastRow = 1 + OutOfArmXlsxColumns.TemplateDataRows;
                ApplyListValidation(ws, 1, 2, lastRow, lists, 1, types.Count);
                ApplyListValidation(ws, 6, 2, lastRow, lists, 2, addresses.Count);
                ApplyListValidation(ws, 8, 2, lastRow, lists, 3, warehouses.Count);

                book.SaveAs(filePath);
            }
        }

        private static void WriteListColumn(IXLWorksheet sheet, int col, IList<string> values)
        {
            if (values == null || values.Count == 0)
            {
                sheet.Cell(1, col).Value = "";
                return;
            }

            for (var i = 0; i < values.Count; i++)
                sheet.Cell(i + 1, col).Value = values[i];
        }

        private static void ApplyListValidation(IXLWorksheet ws, int col, int rowFrom, int rowTo, IXLWorksheet lists,
            int listCol, int listCount)
        {
            if (listCount <= 0) return;
            var source = lists.Range(1, listCol, listCount, listCol);
            var range = ws.Range(rowFrom, col, rowTo, col);
            var validation = range.CreateDataValidation();
            validation.AllowedValues = XLAllowedValues.List;
            validation.List(source);
            validation.InCellDropdown = true;
            validation.ShowErrorMessage = true;
        }
    }
}