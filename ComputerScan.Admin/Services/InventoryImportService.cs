using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using ComputerScan.Admin.Data;
using ComputerScan.Admin.Models;
using ComputerScan.Client.Models;

namespace ComputerScan.Admin.Services
{
    public sealed class ImportResult
    {
        public int RowsTotal { get; set; }
        public int RowsApplied { get; set; }
        public int RowsSkipped { get; set; }
        public bool RenameSucceeded { get; set; }
        public string RenameError { get; set; }
        public string JournalPath { get; set; }
        public List<string> Warnings { get; } = new List<string>();
        public List<string> Errors { get; } = new List<string>();
    }

    public static class InventoryImportService
    {
        public static bool IsFileAlreadyImported(string databasePath, string csvPath)
        {
            if (!File.Exists(csvPath)) return false;
            var hash = ComputeFileHash(csvPath);
            using (var conn = DatabaseInitializer.Open(databasePath))
                return WasFileImported(conn, hash);
        }

        public static ImportResult ImportFromFile(string databasePath, string csvPath, bool forceReimportFile)
        {
            var result = new ImportResult();
            var read = CsvInventoryReader.Read(csvPath);
            if (read.Errors.Count > 0)
            {
                result.Errors.AddRange(read.Errors);
                return result;
            }

            result.RowsTotal = read.Records.Count;
            var fileHash = ComputeFileHash(csvPath);
            var now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            var user = Environment.UserName ?? "";

            using (var conn = DatabaseInitializer.Open(databasePath))
            {
                if (!forceReimportFile && WasFileImported(conn, fileHash))
                    result.Warnings.Add("Этот файл уже импортировался ранее (совпадение хэша). Строки с тем же ФИО и датой сбора будут пропущены.");

                var recordsToApply = ImportApplyPlanner.SelectRecordsToApply(conn, read.Records);
                var applyByFio = new Dictionary<string, InventoryRecord>(StringComparer.CurrentCulture);
                foreach (var r in recordsToApply)
                {
                    if (!string.IsNullOrWhiteSpace(r.Fio))
                        applyByFio[r.Fio.Trim()] = r;
                }

                using (var trans = conn.BeginTransaction())
                {
                    try
                    {
                        foreach (var rec in read.Records)
                        {
                            if (string.IsNullOrWhiteSpace(rec.Fio))
                            {
                                result.Errors.Add("Пропуск строки без ФИО (дата: " + rec.ScanDate + ").");
                                result.RowsSkipped++;
                                continue;
                            }

                            if (WasRowImported(conn, trans, rec.Fio, rec.ScanDate))
                            {
                                result.RowsSkipped++;
                                continue;
                            }

                            long personId;
                            string existingScan;
                            var isNewPerson = !TryGetPerson(conn, trans, rec.Fio, out personId, out existingScan);
                            if (!isNewPerson && !ScanDateHelper.IsNewerThan(rec.ScanDate, existingScan))
                            {
                                result.RowsSkipped++;
                                continue;
                            }

                            var armIssues = ArmImportValidator.ValidateRecord(conn, rec, applyByFio);
                            if (armIssues.Count > 0)
                            {
                                result.Warnings.Add(
                                    "Неполноценный состав АРМ — строка импортирована с предупреждением.");
                                result.Warnings.AddRange(armIssues);
                            }

                            if (isNewPerson)
                                personId = InsertPerson(conn, trans, rec, now);
                            else
                                UpdatePerson(conn, trans, personId, rec, now);

                            ApplyEquipment(conn, trans, personId, rec, user, now);
                            UpsertEquipmentSnapshots(conn, trans, rec, csvPath, now);
                            InsertImportedRow(conn, trans, rec.Fio, rec.ScanDate);
                            result.RowsApplied++;
                        }

                        InsertImportLog(conn, trans, csvPath, fileHash, now, result.RowsTotal, result.RowsApplied,
                            result.RowsSkipped, renameSucceeded: 0);

                        trans.Commit();
                    }
                    catch
                    {
                        trans.Rollback();
                        throw;
                    }
                }
            }

            try
            {
                result.JournalPath = JournalRename.TryRenameToJournal(csvPath);
                result.RenameSucceeded = true;
                using (var conn = DatabaseInitializer.Open(databasePath))
                    UpdateImportLogRename(conn, csvPath, fileHash, 1);
            }
            catch (Exception ex)
            {
                result.RenameSucceeded = false;
                result.RenameError = ex.Message;
                result.Warnings.Add("Импорт в БД выполнен. Не удалось переименовать файл: " + ex.Message);
            }

            return result;
        }

        private static string ComputeFileHash(string path)
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(path))
            {
                var hash = sha.ComputeHash(stream);
                return BitConverter.ToString(hash).Replace("-", "");
            }
        }

        private static bool WasFileImported(SQLiteConnection conn, string hash)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT COUNT(*) FROM ImportLog WHERE FileHash = @h";
                cmd.Parameters.AddWithValue("@h", hash);
                return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
            }
        }

        private static bool WasRowImported(SQLiteConnection conn, SQLiteTransaction trans, string fio, string scanDate)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = trans;
                cmd.CommandText = "SELECT COUNT(*) FROM ImportedRow WHERE Fio = @f AND ScanDate = @d";
                cmd.Parameters.AddWithValue("@f", fio);
                cmd.Parameters.AddWithValue("@d", scanDate ?? "");
                return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
            }
        }

        private static bool TryGetPerson(SQLiteConnection conn, SQLiteTransaction trans, string fio, out long personId, out string lastScan)
        {
            personId = 0;
            lastScan = null;
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = trans;
                cmd.CommandText = "SELECT Id, LastScanDate FROM Person WHERE Fio = @f";
                cmd.Parameters.AddWithValue("@f", fio);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return false;
                    personId = r.GetInt64(0);
                    lastScan = r.IsDBNull(1) ? null : r.GetString(1);
                    return true;
                }
            }
        }

        private static long InsertPerson(SQLiteConnection conn, SQLiteTransaction trans, InventoryRecord rec, string now)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = trans;
                cmd.CommandText =
                    @"INSERT INTO Person (Fio, Kabinet, Address, VipNetPurpose, LastScanDate, UpdatedAt)
                      VALUES (@fio, @kab, @addr, @vip, @scan, @upd)";
                BindPerson(cmd, rec, now);
                cmd.ExecuteNonQuery();
                cmd.CommandText = "SELECT last_insert_rowid()";
                cmd.Parameters.Clear();
                return (long)cmd.ExecuteScalar();
            }
        }

        private static void UpdatePerson(SQLiteConnection conn, SQLiteTransaction trans, long personId, InventoryRecord rec, string now)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = trans;
                cmd.CommandText =
                    @"UPDATE Person SET Kabinet=@kab, Address=@addr, VipNetPurpose=@vip, LastScanDate=@scan, UpdatedAt=@upd
                      WHERE Id=@id";
                BindPerson(cmd, rec, now);
                cmd.Parameters.AddWithValue("@id", personId);
                cmd.ExecuteNonQuery();
            }
        }

        private static void BindPerson(SQLiteCommand cmd, InventoryRecord rec, string now)
        {
            cmd.Parameters.AddWithValue("@fio", rec.Fio ?? "");
            cmd.Parameters.AddWithValue("@kab", rec.Kabinet ?? "");
            cmd.Parameters.AddWithValue("@addr", rec.Address ?? "");
            cmd.Parameters.AddWithValue("@vip", rec.VipNetPurpose ?? "");
            cmd.Parameters.AddWithValue("@scan", rec.ScanDate ?? "");
            cmd.Parameters.AddWithValue("@upd", now);
        }

        private static void UpsertEquipmentSnapshots(SQLiteConnection conn, SQLiteTransaction trans,
            InventoryRecord rec, string sourceFile, string importedAt)
        {
            var pcInv = (rec.PcInventoryNumber ?? "").Trim();
            if (pcInv.Length == 0)
            {
                foreach (var u in ArmCompositionParser.Parse(rec.ArmComposition))
                {
                    if (ReportCharacteristicFormatter.IsComputer(u.EquipmentType))
                    {
                        pcInv = u.InventoryNumber;
                        break;
                    }
                }
            }

            if (!string.IsNullOrEmpty(pcInv))
            {
                var pcId = EquipmentSnapshotService.FindEquipmentIdByInventory(conn, trans, pcInv);
                if (pcId.HasValue)
                    EquipmentSnapshotService.UpsertPcSnapshot(conn, trans, pcId.Value, rec, sourceFile, importedAt);
            }

            var monInv = (rec.MonitorInventoryNumber ?? "").Trim();
            if (monInv.Length == 0)
            {
                foreach (var u in ArmCompositionParser.Parse(rec.ArmComposition))
                {
                    if (ReportCharacteristicFormatter.IsMonitor(u.EquipmentType))
                    {
                        monInv = u.InventoryNumber;
                        break;
                    }
                }
            }

            if (!string.IsNullOrEmpty(monInv) && !string.IsNullOrWhiteSpace(rec.Monitors))
                EquipmentSnapshotService.UpdateEquipmentSnapshotDetail(conn, trans, monInv, rec.Monitors);

            var prnInv = (rec.PrinterInventoryNumber ?? "").Trim();
            if (prnInv.Length == 0)
            {
                foreach (var u in ArmCompositionParser.Parse(rec.ArmComposition))
                {
                    if (ReportCharacteristicFormatter.IsPrintDevice(u.EquipmentType))
                    {
                        prnInv = u.InventoryNumber;
                        break;
                    }
                }
            }

            var printSnap = ReportCharacteristicFormatter.BuildPrintSnapshot(
                rec.PrinterModel, rec.PrinterConnection, rec.PrinterSnapshot);
            if (!string.IsNullOrEmpty(prnInv) && !string.IsNullOrWhiteSpace(printSnap))
                EquipmentSnapshotService.UpdateEquipmentSnapshotDetail(conn, trans, prnInv, printSnap);
        }

        private static void ApplyEquipment(SQLiteConnection conn, SQLiteTransaction trans, long personId, InventoryRecord rec, string user, string now)
        {
            var units = ArmCompositionParser.Parse(rec.ArmComposition);
            var importedInv = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var u in units)
            {
                importedInv.Add(u.InventoryNumber);
                UpsertEquipmentUnit(conn, trans, personId, u, rec.ScanDate, user, now);
            }

            var toDisposition = new List<Tuple<long, string>>();
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = trans;
                cmd.CommandText =
                    "SELECT Id, InventoryNumber FROM Equipment WHERE PersonId = @pid AND Status = @st";
                cmd.Parameters.AddWithValue("@pid", personId);
                cmd.Parameters.AddWithValue("@st", EquipmentStatuses.OnArm);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        var id = r.GetInt64(0);
                        var inv = r.GetString(1);
                        if (!importedInv.Contains(inv))
                            toDisposition.Add(Tuple.Create(id, inv));
                    }
                }
            }

            foreach (var pair in toDisposition)
            {
                using (var cmd = conn.CreateCommand())
                {
                    cmd.Transaction = trans;
                    cmd.CommandText = "UPDATE Equipment SET Status = @st WHERE Id = @id";
                    cmd.Parameters.AddWithValue("@st", EquipmentStatuses.PendingDisposition);
                    cmd.Parameters.AddWithValue("@id", pair.Item1);
                    cmd.ExecuteNonQuery();
                }
                WriteChangeLog(conn, trans, user, "Import", "Equipment", pair.Item1, "Status",
                    EquipmentStatuses.OnArm, EquipmentStatuses.PendingDisposition,
                    "Нет в новом «Состав АРМ» (инв. " + pair.Item2 + ")");
            }
        }

        private static void UpsertEquipmentUnit(SQLiteConnection conn, SQLiteTransaction trans, long personId,
            ArmUnit unit, string scanDate, string user, string now)
        {
            long equipId = 0;
            string oldPerson = null;
            string oldModel = null;
            string oldType = null;
            string oldStatus = null;

            var exists = false;
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = trans;
                cmd.CommandText =
                    "SELECT Id, PersonId, EquipmentType, Model, Status FROM Equipment WHERE InventoryNumber = @inv";
                cmd.Parameters.AddWithValue("@inv", unit.InventoryNumber);
                using (var r = cmd.ExecuteReader())
                {
                    if (r.Read())
                    {
                        exists = true;
                        equipId = r.GetInt64(0);
                        oldPerson = r.IsDBNull(1) ? null : r.GetInt64(1).ToString(CultureInfo.InvariantCulture);
                        oldType = r.IsDBNull(2) ? null : r.GetString(2);
                        oldModel = r.IsDBNull(3) ? null : r.GetString(3);
                        oldStatus = r.IsDBNull(4) ? null : r.GetString(4);
                    }
                }
            }

            if (!exists)
            {
                using (var cmd = conn.CreateCommand())
                {
                    cmd.Transaction = trans;
                    cmd.CommandText =
                        @"INSERT INTO Equipment (InventoryNumber, PersonId, EquipmentType, Model, Status, LastSeenScanDate)
                          VALUES (@inv, @pid, @tp, @md, @st, @scan)";
                    cmd.Parameters.AddWithValue("@inv", unit.InventoryNumber);
                    cmd.Parameters.AddWithValue("@pid", personId);
                    cmd.Parameters.AddWithValue("@tp", unit.EquipmentType ?? "");
                    cmd.Parameters.AddWithValue("@md", unit.Model ?? "");
                    cmd.Parameters.AddWithValue("@st", EquipmentStatuses.OnArm);
                    cmd.Parameters.AddWithValue("@scan", scanDate ?? "");
                    cmd.ExecuteNonQuery();
                    cmd.CommandText = "SELECT last_insert_rowid()";
                    cmd.Parameters.Clear();
                    equipId = (long)cmd.ExecuteScalar();
                }
                WriteChangeLog(conn, trans, user, "Import", "Equipment", equipId, "Created", "", unit.InventoryNumber, null);
                return;
            }

            var newPersonStr = personId.ToString(CultureInfo.InvariantCulture);
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = trans;
                cmd.CommandText =
                    @"UPDATE Equipment SET PersonId=@pid, EquipmentType=@tp, Model=@md, Status=@st,
                      LastSeenScanDate=@scan, WarehouseName=NULL, DispositionNote=NULL WHERE Id=@id";
                cmd.Parameters.AddWithValue("@pid", personId);
                cmd.Parameters.AddWithValue("@tp", unit.EquipmentType ?? "");
                cmd.Parameters.AddWithValue("@md", unit.Model ?? "");
                cmd.Parameters.AddWithValue("@st", EquipmentStatuses.OnArm);
                cmd.Parameters.AddWithValue("@scan", scanDate ?? "");
                cmd.Parameters.AddWithValue("@id", equipId);
                cmd.ExecuteNonQuery();
            }

            if (oldPerson != newPersonStr)
                WriteChangeLog(conn, trans, user, "Import", "Equipment", equipId, "PersonId", oldPerson, newPersonStr, null);
            if (oldType != (unit.EquipmentType ?? ""))
                WriteChangeLog(conn, trans, user, "Import", "Equipment", equipId, "EquipmentType", oldType, unit.EquipmentType, null);
            if (oldModel != (unit.Model ?? ""))
                WriteChangeLog(conn, trans, user, "Import", "Equipment", equipId, "Model", oldModel, unit.Model, null);
            if (oldStatus != EquipmentStatuses.OnArm && oldStatus != null)
                WriteChangeLog(conn, trans, user, "Import", "Equipment", equipId, "Status", oldStatus, EquipmentStatuses.OnArm, null);
        }

        private static void WriteChangeLog(SQLiteConnection conn, SQLiteTransaction trans, string user, string source,
            string entityType, long entityId, string field, string oldVal, string newVal, string comment)
        {
            var now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = trans;
                cmd.CommandText =
                    @"INSERT INTO ChangeLog (ChangedAt, ChangedBy, Source, EntityType, EntityId, FieldName, OldValue, NewValue, Comment)
                      VALUES (@t, @u, @s, @et, @eid, @f, @o, @n, @c)";
                cmd.Parameters.AddWithValue("@t", now);
                cmd.Parameters.AddWithValue("@u", user);
                cmd.Parameters.AddWithValue("@s", source);
                cmd.Parameters.AddWithValue("@et", entityType);
                cmd.Parameters.AddWithValue("@eid", entityId);
                cmd.Parameters.AddWithValue("@f", field);
                cmd.Parameters.AddWithValue("@o", oldVal ?? "");
                cmd.Parameters.AddWithValue("@n", newVal ?? "");
                cmd.Parameters.AddWithValue("@c", comment ?? "");
                cmd.ExecuteNonQuery();
            }
        }

        private static void InsertImportedRow(SQLiteConnection conn, SQLiteTransaction trans, string fio, string scanDate)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = trans;
                cmd.CommandText = "INSERT OR IGNORE INTO ImportedRow (Fio, ScanDate, LineHash) VALUES (@f, @d, '')";
                cmd.Parameters.AddWithValue("@f", fio);
                cmd.Parameters.AddWithValue("@d", scanDate ?? "");
                cmd.ExecuteNonQuery();
            }
        }

        private static void InsertImportLog(SQLiteConnection conn, SQLiteTransaction trans, string path, string hash,
            string importedAt, int total, int applied, int skipped, int renameSucceeded)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = trans;
                cmd.CommandText =
                    @"INSERT INTO ImportLog (FilePath, FileHash, ImportedAt, RowsTotal, RowsApplied, RowsSkipped, RenameSucceeded)
                      VALUES (@p, @h, @t, @tot, @app, @skip, @ren)";
                cmd.Parameters.AddWithValue("@p", path);
                cmd.Parameters.AddWithValue("@h", hash);
                cmd.Parameters.AddWithValue("@t", importedAt);
                cmd.Parameters.AddWithValue("@tot", total);
                cmd.Parameters.AddWithValue("@app", applied);
                cmd.Parameters.AddWithValue("@skip", skipped);
                cmd.Parameters.AddWithValue("@ren", renameSucceeded);
                cmd.ExecuteNonQuery();
            }
        }

        private static void UpdateImportLogRename(SQLiteConnection conn, string path, string hash, int renameSucceeded)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    @"UPDATE ImportLog SET RenameSucceeded = @r WHERE FileHash = @h AND FilePath = @p";
                cmd.Parameters.AddWithValue("@r", renameSucceeded);
                cmd.Parameters.AddWithValue("@h", hash);
                cmd.Parameters.AddWithValue("@p", path);
                cmd.ExecuteNonQuery();
            }
        }
    }
}