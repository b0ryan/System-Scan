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

                var rowKinds = new ImportRowKind[read.Records.Count];
                for (var ri = 0; ri < read.Records.Count; ri++)
                {
                    rowKinds[ri] = ImportRowPreparation.Classify(read.Records[ri]);
                    ImportRowPreparation.ApplyFioSubstitution(read.Records[ri], rowKinds[ri]);
                }

                var recordsToApply = ImportApplyPlanner.SelectRecordsToApply(conn, read.Records, rowKinds);
                var applyByArmKey = new Dictionary<string, InventoryRecord>(StringComparer.Ordinal);
                for (var ri = 0; ri < read.Records.Count; ri++)
                {
                    if (rowKinds[ri] == ImportRowKind.DispositionOnly) continue;
                    var r = read.Records[ri];
                    if (!ImportApplyPlanner.ShouldApply(conn, r, rowKinds[ri])) continue;
                    if (!string.IsNullOrWhiteSpace(r.Fio))
                        applyByArmKey[PersonArmIdentity.MakeKeyFromRecord(r)] = r;
                }

                using (var trans = conn.BeginTransaction())
                {
                    try
                    {
                        for (var ri = 0; ri < read.Records.Count; ri++)
                        {
                            var rec = read.Records[ri];
                            var kind = rowKinds[ri];
                            var dedupFio = ImportRowPreparation.DedupFio(rec, kind);

                            if (!ImportApplyPlanner.ShouldApply(conn, rec, kind) ||
                                WasRowImported(conn, trans, dedupFio, rec.ScanDate))
                            {
                                result.RowsSkipped++;
                                continue;
                            }

                            ImportRowPreparation.AddImportWarnings(result, rec, kind);

                            if (kind == ImportRowKind.DispositionOnly)
                            {
                                var units = ImportRowPreparation.CollectArmUnits(rec);
                                if (units.Count == 0)
                                {
                                    result.Warnings.Add("Строка «" + ImportRowPreparation.RowLabel(rec) +
                                                        "»: нет техники для «Техника вне состава» — пропуск.");
                                    result.RowsSkipped++;
                                    continue;
                                }

                                ApplyEquipmentDisposition(conn, trans, rec, user, now, units);
                                UpsertEquipmentSnapshots(conn, trans, null, rec, csvPath, now);
                                InsertImportedRow(conn, trans, dedupFio, rec.ScanDate);
                                result.RowsApplied++;
                                continue;
                            }

                            long personId;
                            string existingScan;
                            var isNewPerson = !PersonImportLookup.TryResolveActivePerson(conn, trans, rec, out personId,
                                out existingScan);

                            var armIssues = ArmImportValidator.ValidateRecord(conn, rec, applyByArmKey);
                            if (armIssues.Count > 0)
                            {
                                result.Warnings.Add(
                                    "Неполноценный состав АРМ — строка импортирована с предупреждением.");
                                result.Warnings.AddRange(armIssues);
                            }

                            if (isNewPerson)
                                personId = InsertPerson(conn, trans, rec, now, result);
                            else
                                UpdatePerson(conn, trans, personId, rec, now);

                            ApplyEquipment(conn, trans, personId, rec, user, now);
                            UpsertEquipmentSnapshots(conn, trans, (int)personId, rec, csvPath, now);
                            InsertImportedRow(conn, trans, dedupFio, rec.ScanDate);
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

        private static long InsertPerson(SQLiteConnection conn, SQLiteTransaction trans, InventoryRecord rec, string now,
            ImportResult result)
        {
            var storedFio = PersonArmIdentity.AllocateUniqueFio(conn, trans, rec.Fio, rec.Kabinet, rec.Address, null);
            var csvFio = PersonArmIdentity.NormalizeFio(rec.Fio);
            if (!string.Equals(storedFio, csvFio, StringComparison.Ordinal))
            {
                result.Warnings.Add(
                    "ФИО «" + csvFio + "» (каб. " + PersonArmIdentity.NormalizeKabinet(rec.Kabinet) + ") сохранено как «" +
                    storedFio + "» — уникальность АРМ (ФИО + кабинет + адрес).");
            }

            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = trans;
                cmd.CommandText =
                    @"INSERT INTO Person (Fio, Kabinet, Address, VipNetPurpose, LastScanDate, UpdatedAt)
                      VALUES (@fio, @kab, @addr, @vip, @scan, @upd)";
                cmd.Parameters.AddWithValue("@fio", storedFio);
                cmd.Parameters.AddWithValue("@kab", PersonArmIdentity.NormalizeKabinet(rec.Kabinet));
                cmd.Parameters.AddWithValue("@addr", PersonArmIdentity.NormalizeAddress(rec.Address));
                cmd.Parameters.AddWithValue("@vip", rec.VipNetPurpose ?? "");
                cmd.Parameters.AddWithValue("@scan", rec.ScanDate ?? "");
                cmd.Parameters.AddWithValue("@upd", now);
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

        private static void UpsertEquipmentSnapshots(SQLiteConnection conn, SQLiteTransaction trans, int? personId,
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
                {
                    var oldSnap = EquipmentSnapshotService.TryLoadPcSnapshot(conn, trans, pcId.Value);
                    if (oldSnap != null)
                    {
                        var diff = PcSnapshotDiffBuilder.Build(oldSnap, rec);
                        if (!string.IsNullOrWhiteSpace(diff))
                        {
                            MovementLogWriter.LogPcSnapshot(conn, trans, "Import", pcId.Value, pcInv,
                                personId, diff);
                        }
                    }

                    EquipmentSnapshotService.UpsertPcSnapshot(conn, trans, pcId.Value, rec, sourceFile, importedAt);
                }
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

        private static void ApplyEquipmentDisposition(SQLiteConnection conn, SQLiteTransaction trans, InventoryRecord rec,
            string user, string now, List<ArmUnit> units)
        {
            foreach (var u in units)
                UpsertEquipmentUnitDisposition(conn, trans, u, rec.ScanDate);
        }

        private static void ApplyEquipment(SQLiteConnection conn, SQLiteTransaction trans, long personId, InventoryRecord rec, string user, string now)
        {
            var units = ImportRowPreparation.CollectArmUnits(rec);
            var importedInv = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var u in units)
            {
                importedInv.Add(u.InventoryNumber);
                UpsertEquipmentUnit(conn, trans, personId, u, rec.ScanDate, user, now);
            }

            var personFio = MovementLogWriter.GetPersonFio(conn, trans, (int)personId);
            var lastKab = "";
            var lastAddr = "";
            using (var locCmd = conn.CreateCommand())
            {
                locCmd.Transaction = trans;
                locCmd.CommandText = "SELECT Kabinet, Address FROM Person WHERE Id = @id";
                locCmd.Parameters.AddWithValue("@id", personId);
                using (var lr = locCmd.ExecuteReader())
                {
                    if (lr.Read())
                    {
                        lastKab = lr.IsDBNull(0) ? "" : lr.GetString(0);
                        lastAddr = lr.IsDBNull(1) ? "" : lr.GetString(1);
                    }
                }
            }

            var toDisposition = new List<Tuple<long, string, string>>();
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = trans;
                cmd.CommandText =
                    "SELECT Id, InventoryNumber, EquipmentType FROM Equipment WHERE PersonId = @pid AND Status = @st";
                cmd.Parameters.AddWithValue("@pid", personId);
                cmd.Parameters.AddWithValue("@st", EquipmentStatuses.OnArm);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        var id = r.GetInt64(0);
                        var inv = r.GetString(1);
                        if (!importedInv.Contains(inv))
                        {
                            var tp = r.IsDBNull(2) ? "" : r.GetString(2);
                            toDisposition.Add(Tuple.Create(id, inv, tp));
                        }
                    }
                }
            }

            foreach (var pair in toDisposition)
            {
                using (var cmd = conn.CreateCommand())
                {
                    cmd.Transaction = trans;
                    cmd.CommandText =
                        "UPDATE Equipment SET Status = @st, LastArmKabinet = @lk, LastArmAddress = @la WHERE Id = @id";
                    cmd.Parameters.AddWithValue("@st", EquipmentStatuses.PendingDisposition);
                    cmd.Parameters.AddWithValue("@lk", lastKab);
                    cmd.Parameters.AddWithValue("@la", lastAddr);
                    cmd.Parameters.AddWithValue("@id", pair.Item1);
                    cmd.ExecuteNonQuery();
                }
                MovementLogWriter.LogMove(conn, trans, "Import", pair.Item1, pair.Item3, pair.Item2,
                    personFio, "", (int)personId, null,
                    "Нет в новом «Состав АРМ»");
            }
        }

        private static void UpsertEquipmentUnitDisposition(SQLiteConnection conn, SQLiteTransaction trans, ArmUnit unit,
            string scanDate)
        {
            if (unit == null || string.IsNullOrWhiteSpace(unit.InventoryNumber)) return;

            long equipId = 0;
            var exists = false;
            string oldPerson = null;
            string oldType = null;
            string oldModel = null;
            string oldStatus = null;
            string oldWarehouse = null;

            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = trans;
                cmd.CommandText =
                    "SELECT Id, PersonId, EquipmentType, Model, Status, WarehouseName FROM Equipment WHERE InventoryNumber = @inv";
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
                        oldWarehouse = r.IsDBNull(5) ? null : r.GetString(5);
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
                          VALUES (@inv, NULL, @tp, @md, @st, @scan)";
                    cmd.Parameters.AddWithValue("@inv", unit.InventoryNumber);
                    cmd.Parameters.AddWithValue("@tp", unit.EquipmentType ?? "");
                    cmd.Parameters.AddWithValue("@md", unit.Model ?? "");
                    cmd.Parameters.AddWithValue("@st", EquipmentStatuses.PendingDisposition);
                    cmd.Parameters.AddWithValue("@scan", scanDate ?? "");
                    cmd.ExecuteNonQuery();
                    cmd.CommandText = "SELECT last_insert_rowid()";
                    cmd.Parameters.Clear();
                    equipId = (long)cmd.ExecuteScalar();
                }

                MovementLogWriter.LogCreated(conn, trans, "Import", equipId, unit.EquipmentType, unit.InventoryNumber,
                    null, "",
                    "Импорт без карточки АРМ (нет ФИО и кабинета)");
                return;
            }

            int? fromPersonId = null;
            if (!string.IsNullOrEmpty(oldPerson) &&
                int.TryParse(oldPerson, NumberStyles.Integer, CultureInfo.InvariantCulture, out var opid))
                fromPersonId = opid;

            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = trans;
                cmd.CommandText =
                    @"UPDATE Equipment SET PersonId = NULL, EquipmentType = @tp, Model = @md, Status = @st,
                      LastSeenScanDate = @scan, WarehouseName = NULL, DispositionNote = NULL WHERE Id = @id";
                cmd.Parameters.AddWithValue("@tp", unit.EquipmentType ?? "");
                cmd.Parameters.AddWithValue("@md", unit.Model ?? "");
                cmd.Parameters.AddWithValue("@st", EquipmentStatuses.PendingDisposition);
                cmd.Parameters.AddWithValue("@scan", scanDate ?? "");
                cmd.Parameters.AddWithValue("@id", equipId);
                cmd.ExecuteNonQuery();
            }

            if (oldStatus != EquipmentStatuses.PendingDisposition || fromPersonId.HasValue)
            {
                var fromText = ResolveImportFromText(conn, trans, oldPerson, oldStatus, oldWarehouse);
                MovementLogWriter.LogMove(conn, trans, "Import", equipId, unit.EquipmentType, unit.InventoryNumber,
                    fromText, "Вне состава", fromPersonId, null,
                    "Импорт без карточки АРМ (нет ФИО и кабинета)");
            }

            var charDetails = BuildCharacteristicDetails(oldType, unit.EquipmentType, oldModel, unit.Model);
            if (!string.IsNullOrEmpty(charDetails))
                MovementLogWriter.LogCharacteristic(conn, trans, "Import", equipId, unit.EquipmentType,
                    unit.InventoryNumber, fromPersonId, charDetails);
        }

        private static void UpsertEquipmentUnit(SQLiteConnection conn, SQLiteTransaction trans, long personId,
            ArmUnit unit, string scanDate, string user, string now)
        {
            long equipId = 0;
            string oldPerson = null;
            string oldModel = null;
            string oldType = null;
            string oldStatus = null;
            string oldWarehouse = null;

            var exists = false;
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = trans;
                cmd.CommandText =
                    "SELECT Id, PersonId, EquipmentType, Model, Status, WarehouseName FROM Equipment WHERE InventoryNumber = @inv";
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
                        oldWarehouse = r.IsDBNull(5) ? null : r.GetString(5);
                    }
                }
            }

            if (!exists)
            {
                using (var cmd = conn.CreateCommand())
                {
                    cmd.Transaction = trans;
                    cmd.CommandText =
                        @"INSERT INTO Equipment (InventoryNumber, PersonId, EquipmentType, Model, Status, DispositionNote, LastSeenScanDate)
                          VALUES (@inv, @pid, @tp, @md, @st, @note, @scan)";
                    cmd.Parameters.AddWithValue("@inv", unit.InventoryNumber);
                    cmd.Parameters.AddWithValue("@pid", personId);
                    cmd.Parameters.AddWithValue("@tp", unit.EquipmentType ?? "");
                    cmd.Parameters.AddWithValue("@md", unit.Model ?? "");
                    cmd.Parameters.AddWithValue("@st", EquipmentStatuses.OnArm);
                    cmd.Parameters.AddWithValue("@note", NoteParam(unit.Comment));
                    cmd.Parameters.AddWithValue("@scan", scanDate ?? "");
                    cmd.ExecuteNonQuery();
                    cmd.CommandText = "SELECT last_insert_rowid()";
                    cmd.Parameters.Clear();
                    equipId = (long)cmd.ExecuteScalar();
                }
                var ownerFio = MovementLogWriter.GetPersonFio(conn, trans, (int)personId);
                MovementLogWriter.LogCreated(conn, trans, "Import", equipId, unit.EquipmentType, unit.InventoryNumber,
                    (int)personId, ownerFio);
                return;
            }

            var newPersonStr = personId.ToString(CultureInfo.InvariantCulture);
            var toFio = MovementLogWriter.GetPersonFio(conn, trans, (int)personId);
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = trans;
                cmd.CommandText =
                    @"UPDATE Equipment SET PersonId=@pid, EquipmentType=@tp, Model=@md, Status=@st,
                      LastSeenScanDate=@scan, WarehouseName=NULL, DispositionNote=@note WHERE Id=@id";
                cmd.Parameters.AddWithValue("@pid", personId);
                cmd.Parameters.AddWithValue("@tp", unit.EquipmentType ?? "");
                cmd.Parameters.AddWithValue("@md", unit.Model ?? "");
                cmd.Parameters.AddWithValue("@st", EquipmentStatuses.OnArm);
                cmd.Parameters.AddWithValue("@scan", scanDate ?? "");
                cmd.Parameters.AddWithValue("@note", NoteParam(unit.Comment));
                cmd.Parameters.AddWithValue("@id", equipId);
                cmd.ExecuteNonQuery();
            }

            int? fromPersonId = null;
            if (!string.IsNullOrEmpty(oldPerson) && int.TryParse(oldPerson, NumberStyles.Integer, CultureInfo.InvariantCulture, out var opid))
                fromPersonId = opid;

            if (oldPerson != newPersonStr)
            {
                var fromText = ResolveImportFromText(conn, trans, oldPerson, oldStatus, oldWarehouse);
                MovementLogWriter.LogMove(conn, trans, "Import", equipId, unit.EquipmentType, unit.InventoryNumber,
                    fromText, toFio, fromPersonId, (int)personId, null);
            }
            else if (oldStatus == EquipmentStatuses.PendingDisposition)
            {
                MovementLogWriter.LogMove(conn, trans, "Import", equipId, unit.EquipmentType, unit.InventoryNumber,
                    "", toFio, null, (int)personId, "Снова в составе АРМ");
            }
            else if (oldStatus == EquipmentStatuses.OnWarehouse)
            {
                MovementLogWriter.LogMove(conn, trans, "Import", equipId, unit.EquipmentType, unit.InventoryNumber,
                    MovementLogWriter.FormatWarehouse(oldWarehouse), toFio, null, (int)personId, null);
            }

            var charDetails = BuildCharacteristicDetails(oldType, unit.EquipmentType, oldModel, unit.Model);
            if (!string.IsNullOrEmpty(charDetails))
            {
                MovementLogWriter.LogCharacteristic(conn, trans, "Import", equipId, unit.EquipmentType,
                    unit.InventoryNumber, (int)personId, charDetails);
            }
        }

        private static string ResolveImportFromText(SQLiteConnection conn, SQLiteTransaction trans,
            string oldPersonId, string oldStatus, string warehouseName)
        {
            if (oldStatus == EquipmentStatuses.OnWarehouse && !string.IsNullOrWhiteSpace(warehouseName))
                return MovementLogWriter.FormatWarehouse(warehouseName);
            if (!string.IsNullOrEmpty(oldPersonId) &&
                int.TryParse(oldPersonId, NumberStyles.Integer, CultureInfo.InvariantCulture, out var pid))
                return MovementLogWriter.GetPersonFio(conn, trans, pid);
            return "";
        }

        private static string BuildCharacteristicDetails(string oldType, string newType, string oldModel, string newModel)
        {
            var parts = new System.Collections.Generic.List<string>();
            var nt = newType ?? "";
            var nm = newModel ?? "";
            if (oldType != nt)
                parts.Add("Тип: «" + (oldType ?? "") + "» → «" + nt + "»");
            if (oldModel != nm)
                parts.Add("Модель: «" + (oldModel ?? "") + "» → «" + nm + "»");
            return parts.Count == 0 ? "" : string.Join("; ", parts);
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

        private static object NoteParam(string comment)
        {
            var t = (comment ?? "").Trim();
            return t.Length > 0 ? (object)t : DBNull.Value;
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