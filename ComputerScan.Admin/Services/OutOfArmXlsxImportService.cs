using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.IO;
using System.Linq;
using ClosedXML.Excel;
using ComputerScan.Admin.Data;
using ComputerScan.Admin.Models;

namespace ComputerScan.Admin.Services
{
    public static class OutOfArmXlsxImportService
    {
        public static ImportResult ImportFromFile(string databasePath, string filePath)
        {
            var result = new ImportResult();
            if (!File.Exists(filePath))
            {
                result.Errors.Add("Файл не найден.");
                return result;
            }

            using (var book = new XLWorkbook(filePath))
            {
                var ws = book.Worksheets.FirstOrDefault(w =>
                              string.Equals(w.Name, OutOfArmXlsxColumns.SheetImportName, StringComparison.OrdinalIgnoreCase))
                          ?? book.Worksheets.Worksheet(1);

                if (!ValidateHeader(ws, result)) return result;

                var rows = ReadDataRows(ws);
                result.RowsTotal = rows.Count;
                if (rows.Count == 0)
                {
                    result.Warnings.Add("Нет строк данных (только заголовок).");
                    return result;
                }

                using (var conn = DatabaseInitializer.Open(databasePath))
                using (var trans = conn.BeginTransaction())
                {
                    var types = new HashSet<string>(ReferenceItemRepository.GetValues(conn, ReferenceListNames.EquipmentType),
                        StringComparer.CurrentCultureIgnoreCase);
                    var addresses = new HashSet<string>(
                        ReferenceItemRepository.GetValues(conn, ReferenceListNames.Address),
                        StringComparer.CurrentCultureIgnoreCase);
                    var warehouses = new HashSet<string>(
                        ReferenceItemRepository.GetValues(conn, ReferenceListNames.Warehouse),
                        StringComparer.CurrentCultureIgnoreCase);

                    var reservedInv = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var row in rows)
                    {
                        try
                        {
                            if (TryImportRow(conn, trans, row, types, addresses, warehouses, reservedInv, result))
                                result.RowsApplied++;
                            else
                                result.RowsSkipped++;
                        }
                        catch (Exception ex)
                        {
                            result.RowsSkipped++;
                            result.Errors.Add("Строка " + row.LineNumber + ": " + ex.Message);
                        }
                    }

                    if (result.Errors.Count == 0)
                        trans.Commit();
                }
            }

            return result;
        }

        private static bool ValidateHeader(IXLWorksheet ws, ImportResult result)
        {
            for (var c = 0; c < OutOfArmXlsxColumns.Count; c++)
            {
                var expected = OutOfArmXlsxColumns.Headers[c];
                var actual = Cell(ws, 1, c + 1);
                if (!string.Equals(actual, expected, StringComparison.Ordinal))
                {
                    result.Errors.Add(
                        "Неверный заголовок столбца " + (c + 1) + ": ожидается «" + expected + "», в файле «" + actual + "».");
                }
            }

            return result.Errors.Count == 0;
        }

        private static List<RowData> ReadDataRows(IXLWorksheet ws)
        {
            var list = new List<RowData>();
            var rowNum = 2;
            while (true)
            {
                var values = new string[OutOfArmXlsxColumns.Count];
                var empty = true;
                for (var c = 0; c < OutOfArmXlsxColumns.Count; c++)
                {
                    values[c] = Cell(ws, rowNum, c + 1);
                    if (!string.IsNullOrWhiteSpace(values[c])) empty = false;
                }

                if (empty) break;
                list.Add(new RowData { LineNumber = rowNum, Values = values });
                rowNum++;
            }

            return list;
        }

        private static bool TryImportRow(SQLiteConnection conn, SQLiteTransaction trans, RowData row,
            HashSet<string> types, HashSet<string> addresses, HashSet<string> warehouses,
            HashSet<string> reservedInv, ImportResult result)
        {
            var v = row.Values;
            var equipType = Trim(v[OutOfArmXlsxColumns.Type]);
            var inv = Trim(v[OutOfArmXlsxColumns.Inv]);
            var model = Trim(v[OutOfArmXlsxColumns.Model]);
            var characteristics = Trim(v[OutOfArmXlsxColumns.Characteristics]);
            var comment = Trim(v[OutOfArmXlsxColumns.Comment]);
            var address = Trim(v[OutOfArmXlsxColumns.Address]);
            var kabinet = Trim(v[OutOfArmXlsxColumns.Kabinet]);
            var warehouse = Trim(v[OutOfArmXlsxColumns.Warehouse]);

            if (inv.Length == 0)
            {
                result.Errors.Add("Строка " + row.LineNumber + ": не указан инв. №.");
                return false;
            }

            if (equipType.Length == 0)
            {
                result.Errors.Add("Строка " + row.LineNumber + ": не указан тип техники.");
                return false;
            }

            if (!types.Contains(equipType))
            {
                result.Errors.Add("Строка " + row.LineNumber + ": тип «" + equipType + "» отсутствует в справочнике.");
                return false;
            }

            if (address.Length > 0 && !addresses.Contains(address))
            {
                result.Errors.Add("Строка " + row.LineNumber + ": адрес «" + address + "» отсутствует в справочнике.");
                return false;
            }

            if (warehouse.Length > 0 && !warehouses.Contains(warehouse))
            {
                result.Errors.Add("Строка " + row.LineNumber + ": склад «" + warehouse + "» отсутствует в справочнике.");
                return false;
            }

            string storedInv;
            try
            {
                storedInv = EquipmentInventoryAllocator.Allocate(inv, equipType, n =>
                    InventoryNumberTaken(conn, trans, n) || reservedInv.Contains(n));
            }
            catch (Exception ex)
            {
                result.Errors.Add("Строка " + row.LineNumber + ": " + ex.Message);
                return false;
            }

            reservedInv.Add(storedInv);
            if (!string.Equals(storedInv, inv, StringComparison.OrdinalIgnoreCase))
            {
                result.Warnings.Add(
                    "Строка " + row.LineNumber + ": инв. № записан как «" + storedInv + "» (в файле «" + inv + "»).");
            }

            if (!string.IsNullOrEmpty(kabinet) && !string.IsNullOrEmpty(warehouse))
                warehouse = "";

            string whStore = null;
            string kabStore = null;
            if (!string.IsNullOrEmpty(address) && !string.IsNullOrEmpty(kabinet))
                kabStore = kabinet;
            else if (!string.IsNullOrEmpty(address) && !string.IsNullOrEmpty(warehouse))
                whStore = warehouse;

            var addrStore = address.Length > 0 ? address : null;
            var now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

            long equipId;
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = trans;
                cmd.CommandText =
                    @"INSERT INTO Equipment (InventoryNumber, PersonId, EquipmentType, Model, Status, SnapshotDetail,
                      DispositionNote, WarehouseName, LastArmKabinet, LastArmAddress, LastSeenScanDate)
                      VALUES (@inv, NULL, @tp, @md, @st, @sd, @note, @wh, @kab, @addr, @dt)";
                cmd.Parameters.AddWithValue("@inv", storedInv);
                cmd.Parameters.AddWithValue("@tp", equipType);
                cmd.Parameters.AddWithValue("@md", model);
                cmd.Parameters.AddWithValue("@st", EquipmentStatuses.PendingDisposition);
                cmd.Parameters.AddWithValue("@sd", characteristics);
                cmd.Parameters.AddWithValue("@note", comment.Length > 0 ? (object)comment : DBNull.Value);
                cmd.Parameters.AddWithValue("@wh", (object)whStore ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@kab", (object)kabStore ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@addr", (object)addrStore ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@dt", now);
                cmd.ExecuteNonQuery();
                cmd.CommandText = "SELECT last_insert_rowid()";
                cmd.Parameters.Clear();
                equipId = (long)cmd.ExecuteScalar();
            }

            var loc = FormatImportLocation(kabStore, whStore);
            var details = "Импорт XLSX (вне состава АРМ)";
            if (!string.IsNullOrEmpty(loc)) details += " — " + loc;
            if (!string.IsNullOrEmpty(addrStore)) details += ", адрес: " + addrStore;
            MovementLogWriter.LogCreated(conn, trans, EquipmentAdminService.SourceAdmin, equipId, equipType, storedInv, null,
                "Вне состава", details);
            return true;
        }

        private static string FormatImportLocation(string kabinet, string warehouse)
        {
            if (!string.IsNullOrWhiteSpace(kabinet)) return "кабинет " + kabinet;
            if (!string.IsNullOrWhiteSpace(warehouse)) return "склад «" + warehouse + "»";
            return "";
        }

        private static bool InventoryNumberTaken(SQLiteConnection conn, SQLiteTransaction trans, string inv)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = trans;
                cmd.CommandText = "SELECT 1 FROM Equipment WHERE InventoryNumber = @inv LIMIT 1";
                cmd.Parameters.AddWithValue("@inv", inv);
                return cmd.ExecuteScalar() != null;
            }
        }

        private static string Cell(IXLWorksheet ws, int row, int col)
        {
            var cell = ws.Cell(row, col);
            if (cell.IsEmpty()) return "";
            return (cell.GetString() ?? "").Trim();
        }

        private static string Trim(string s) => (s ?? "").Trim();

        private sealed class RowData
        {
            public int LineNumber { get; set; }
            public string[] Values { get; set; }
        }
    }
}