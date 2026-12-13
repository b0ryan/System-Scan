using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SQLite;
using System.Globalization;
using ComputerScan.Admin.Data;
using ComputerScan.Admin.Models;

namespace ComputerScan.Admin.Services
{
    public static class EquipmentRepairService
    {
        public const string RepairLocationLabel = "Ремонт";

        public sealed class EquipmentLookupRow
        {
            public int Id { get; set; }
            public string InventoryNumber { get; set; }
            public string EquipmentType { get; set; }
            public string Model { get; set; }
            public string Status { get; set; }
            public string LocationSummary { get; set; }
        }

        public static EquipmentLookupRow FindByInventoryNumber(string databasePath, string inventoryNumber)
        {
            var inv = (inventoryNumber ?? "").Trim();
            if (inv.Length == 0) return null;
            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    LookupSelectSql + " WHERE e.InventoryNumber = @inv COLLATE NOCASE LIMIT 1";
                cmd.Parameters.AddWithValue("@inv", inv);
                using (var r = cmd.ExecuteReader())
                    return r.Read() ? ReadLookupRow(r) : null;
            }
        }

        public static EquipmentLookupRow FindByEquipmentId(string databasePath, int equipmentId)
        {
            if (equipmentId <= 0) return null;
            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = LookupSelectSql + " WHERE e.Id = @id LIMIT 1";
                cmd.Parameters.AddWithValue("@id", equipmentId);
                using (var r = cmd.ExecuteReader())
                    return r.Read() ? ReadLookupRow(r) : null;
            }
        }

        public static List<EquipmentLookupRow> SearchByInventoryPrefix(string databasePath, string query, int limit = 40)
        {
            var q = (query ?? "").Trim();
            var list = new List<EquipmentLookupRow>();
            if (q.Length == 0 || limit <= 0) return list;

            var exactParam = q;
            var baseInv = EquipmentInventoryAllocator.StripNumericSuffix(q);
            var dashPattern = EscapeLike(baseInv) + "-%";
            var prefixPattern = EscapeLike(q) + "%";

            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    LookupSelectSql +
                    @" WHERE e.InventoryNumber = @exact COLLATE NOCASE
                          OR e.InventoryNumber LIKE @dash ESCAPE '\'
                          OR e.InventoryNumber LIKE @prefix ESCAPE '\'
                      ORDER BY e.InventoryNumber COLLATE NOCASE
                      LIMIT @lim";
                cmd.Parameters.AddWithValue("@exact", exactParam);
                cmd.Parameters.AddWithValue("@dash", dashPattern);
                cmd.Parameters.AddWithValue("@prefix", prefixPattern);
                cmd.Parameters.AddWithValue("@lim", limit);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                        list.Add(ReadLookupRow(r));
                }
            }

            return list;
        }

        private const string LookupSelectSql =
            @"SELECT e.Id, e.InventoryNumber, e.EquipmentType, e.Model, e.Status, e.WarehouseName,
                     p.Fio, p.Address, p.Kabinet, e.LastArmAddress, e.LastArmKabinet
              FROM Equipment e
              LEFT JOIN Person p ON p.Id = e.PersonId";

        private static EquipmentLookupRow ReadLookupRow(SQLiteDataReader r)
        {
            var status = Str(r, 4);
            return new EquipmentLookupRow
            {
                Id = r.GetInt32(0),
                InventoryNumber = Str(r, 1),
                EquipmentType = Str(r, 2),
                Model = Str(r, 3),
                Status = status,
                LocationSummary = FormatCurrentLocation(status, Str(r, 5), Str(r, 6), Str(r, 7), Str(r, 8),
                    Str(r, 9), Str(r, 10))
            };
        }

        private static string EscapeLike(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");
        }

        public static DataTable LoadInRepair(string databasePath)
        {
            var table = new DataTable();
            table.Columns.Add("Id", typeof(int));
            table.Columns.Add("Инв. №", typeof(string));
            table.Columns.Add("Тип", typeof(string));
            table.Columns.Add("Модель", typeof(string));
            table.Columns.Add("Адрес до ремонта", typeof(string));
            table.Columns.Add("Кабинет до ремонта", typeof(string));
            table.Columns.Add("Неисправность", typeof(string));
            table.Columns.Add("Отправлено", typeof(string));

            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    @"SELECT e.Id, e.InventoryNumber, e.EquipmentType, e.Model, e.LastSeenScanDate,
                             e.RepairComment,
                             e.RepairRestoreStatus, e.RepairRestorePersonId, e.RepairRestoreWarehouse,
                             e.RepairRestoreLastArmAddress, e.RepairRestoreLastArmKabinet,
                             p.Fio
                      FROM Equipment e
                      LEFT JOIN Person p ON p.Id = e.RepairRestorePersonId
                      WHERE e.Status = @st
                      ORDER BY e.LastSeenScanDate DESC, e.InventoryNumber COLLATE NOCASE";
                cmd.Parameters.AddWithValue("@st", EquipmentStatuses.InRepair);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        var restoreStatus = Str(r, 6);
                        var addr = FormatRestoreAddress(restoreStatus, Str(r, 9), Str(r, 8), Str(r, 11));
                        var kab = FormatRestoreKabinet(restoreStatus, Str(r, 10), Str(r, 8), Str(r, 11));
                        var model = ReportCharacteristicFormatter.CatalogDisplayModel(Str(r, 2), Str(r, 3), "");
                        table.Rows.Add(r.GetInt32(0), Str(r, 1), Str(r, 2), model, addr, kab, Str(r, 5), Str(r, 4));
                    }
                }
            }

            return table;
        }

        public static DataTable LoadRepairHistory(string databasePath, int limit = 500)
        {
            var table = new DataTable();
            table.Columns.Add("Дата", typeof(string));
            table.Columns.Add("Событие", typeof(string));
            table.Columns.Add("Инв. №", typeof(string));
            table.Columns.Add("Тип", typeof(string));
            table.Columns.Add("Откуда", typeof(string));
            table.Columns.Add("Куда", typeof(string));
            table.Columns.Add("Неисправность", typeof(string));
            table.Columns.Add("Примечание", typeof(string));

            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    @"SELECT m.ChangedAt, m.InventoryNumber, m.EquipmentTypeLabel, m.FromText, m.ToText, m.Details
                      FROM EquipmentMovementLog m
                      WHERE m.ToText = @repair OR m.FromText = @repair
                      ORDER BY m.Id DESC
                      LIMIT @lim";
                cmd.Parameters.AddWithValue("@repair", RepairLocationLabel);
                cmd.Parameters.AddWithValue("@lim", limit);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        var from = Str(r, 3);
                        var to = Str(r, 4);
                        var details = Str(r, 5);
                        var sent = string.Equals(to, RepairLocationLabel, StringComparison.Ordinal);
                        var evt = sent ? "Отправка в ремонт" : "Возврат из ремонта";
                        ParseRepairDetails(sent, details, out var defect, out var note);
                        table.Rows.Add(Str(r, 0), evt, Str(r, 1), Str(r, 2), from, to, defect, note);
                    }
                }
            }

            return table;
        }

        private static void ParseRepairDetails(bool sentToRepair, string details, out string defect, out string note)
        {
            defect = "";
            note = "";
            var d = (details ?? "").Trim();
            if (d.Length == 0) return;

            const string prefix = "Неисправность:";
            if (sentToRepair && d.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                defect = d.Substring(prefix.Length).Trim();
                return;
            }

            if (!sentToRepair)
            {
                note = d;
                const string wasPrefix = "(было:";
                var i = d.IndexOf(wasPrefix, StringComparison.OrdinalIgnoreCase);
                if (i >= 0)
                {
                    var end = d.IndexOf(')', i);
                    if (end > i)
                        defect = d.Substring(i + wasPrefix.Length, end - i - wasPrefix.Length).Trim();
                    note = d.Substring(0, i).Trim();
                }
            }
            else
                note = d;
        }

        public static void SendToRepair(string databasePath, int equipmentId, string defectComment)
        {
            var comment = (defectComment ?? "").Trim();
            if (comment.Length == 0)
                throw new ArgumentException("Укажите неисправность (комментарий).");
            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var trans = conn.BeginTransaction())
            {
                var ctx = LoadContext(conn, trans, equipmentId);
                if (ctx == null) throw new InvalidOperationException("Техника не найдена.");
                if (ctx.Status == EquipmentStatuses.InRepair)
                    throw new InvalidOperationException("Техника уже в ремонте.");
                if (ctx.Status == EquipmentStatuses.WrittenOff)
                    throw new InvalidOperationException("Списанную технику нельзя отправить в ремонт.");

                CaptureRestore(ctx, out var restoreStatus, out var restorePersonId, out var restoreWarehouse,
                    out var restoreAddr, out var restoreKab);

                var now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                var fromText = FormatCurrentLocation(ctx.Status, ctx.WarehouseName, ctx.PersonFio, ctx.PersonKabinet,
                    ctx.PersonAddress, ctx.LastArmAddress, ctx.LastArmKabinet);

                using (var cmd = conn.CreateCommand())
                {
                    cmd.Transaction = trans;
                    cmd.CommandText =
                        @"UPDATE Equipment SET
                            Status = @st,
                            PersonId = NULL,
                            WarehouseName = NULL,
                            RepairRestoreStatus = @rs,
                            RepairRestorePersonId = @rp,
                            RepairRestoreWarehouse = @rw,
                            RepairRestoreLastArmAddress = @ra,
                            RepairRestoreLastArmKabinet = @rk,
                            RepairComment = @cmt,
                            LastSeenScanDate = @dt
                          WHERE Id = @id";
                    cmd.Parameters.AddWithValue("@st", EquipmentStatuses.InRepair);
                    cmd.Parameters.AddWithValue("@rs", restoreStatus);
                    cmd.Parameters.AddWithValue("@rp", (object)restorePersonId ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@rw", restoreWarehouse ?? "");
                    cmd.Parameters.AddWithValue("@ra", restoreAddr ?? "");
                    cmd.Parameters.AddWithValue("@rk", restoreKab ?? "");
                    cmd.Parameters.AddWithValue("@cmt", comment);
                    cmd.Parameters.AddWithValue("@dt", now);
                    cmd.Parameters.AddWithValue("@id", equipmentId);
                    if (cmd.ExecuteNonQuery() == 0)
                        throw new InvalidOperationException("Не удалось обновить запись.");
                }

                MovementLogWriter.LogMove(conn, trans, EquipmentAdminService.SourceAdmin, equipmentId, ctx.EquipmentType,
                    ctx.InventoryNumber, fromText, RepairLocationLabel, ctx.PersonId, null, "Неисправность: " + comment);
                trans.Commit();
            }
        }

        public static void ReturnFromRepair(string databasePath, int equipmentId)
        {
            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var trans = conn.BeginTransaction())
            {
                var ctx = LoadContext(conn, trans, equipmentId);
                if (ctx == null) throw new InvalidOperationException("Техника не найдена.");
                if (ctx.Status != EquipmentStatuses.InRepair)
                    throw new InvalidOperationException("Техника не в ремонте.");

                var restoreStatus = ctx.RepairRestoreStatus ?? "";
                if (restoreStatus.Length == 0)
                    throw new InvalidOperationException("Нет сохранённых данных для возврата из ремонта.");

                int? personId = ctx.RepairRestorePersonId;
                var warehouse = (ctx.RepairRestoreWarehouse ?? "").Trim();
                var lastAddr = ctx.RepairRestoreLastArmAddress ?? "";
                var lastKab = ctx.RepairRestoreLastArmKabinet ?? "";

                if (restoreStatus == EquipmentStatuses.OnArm && (!personId.HasValue || personId.Value <= 0))
                    throw new InvalidOperationException("Не сохранён сотрудник для возврата на АРМ.");

                if (restoreStatus == EquipmentStatuses.OnWarehouse && warehouse.Length == 0)
                    throw new InvalidOperationException("Не сохранён склад для возврата.");

                var newStatus = restoreStatus;
                int? newPersonId = null;
                string newWarehouse = null;
                if (newStatus == EquipmentStatuses.OnArm)
                    newPersonId = personId;
                else if (newStatus == EquipmentStatuses.OnWarehouse)
                    newWarehouse = warehouse;

                using (var cmd = conn.CreateCommand())
                {
                    cmd.Transaction = trans;
                    cmd.CommandText =
                        @"UPDATE Equipment SET
                            Status = @st,
                            PersonId = @pid,
                            WarehouseName = @wh,
                            LastArmAddress = @la,
                            LastArmKabinet = @lk,
                            RepairRestoreStatus = NULL,
                            RepairRestorePersonId = NULL,
                            RepairRestoreWarehouse = NULL,
                            RepairRestoreLastArmAddress = NULL,
                            RepairRestoreLastArmKabinet = NULL,
                            RepairComment = NULL
                          WHERE Id = @id";
                    cmd.Parameters.AddWithValue("@st", newStatus);
                    cmd.Parameters.AddWithValue("@pid", (object)newPersonId ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@wh", (object)newWarehouse ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@la", lastAddr);
                    cmd.Parameters.AddWithValue("@lk", lastKab);
                    cmd.Parameters.AddWithValue("@id", equipmentId);
                    if (cmd.ExecuteNonQuery() == 0)
                        throw new InvalidOperationException("Не удалось обновить запись.");
                }

                var toText = FormatCurrentLocation(newStatus, newWarehouse, ctx.RepairRestorePersonFio,
                    lastKab, lastAddr, lastAddr, lastKab);
                var returnDetails = "Возврат из ремонта";
                if (!string.IsNullOrWhiteSpace(ctx.RepairComment))
                    returnDetails += " (было: " + ctx.RepairComment.Trim() + ")";
                MovementLogWriter.LogMove(conn, trans, EquipmentAdminService.SourceAdmin, equipmentId, ctx.EquipmentType,
                    ctx.InventoryNumber, RepairLocationLabel, toText, null, newPersonId, returnDetails);
                trans.Commit();
            }
        }

        private sealed class RepairContext
        {
            public int Id { get; set; }
            public string InventoryNumber { get; set; }
            public string EquipmentType { get; set; }
            public string Status { get; set; }
            public int? PersonId { get; set; }
            public string PersonFio { get; set; }
            public string PersonAddress { get; set; }
            public string PersonKabinet { get; set; }
            public string WarehouseName { get; set; }
            public string LastArmAddress { get; set; }
            public string LastArmKabinet { get; set; }
            public string RepairRestoreStatus { get; set; }
            public int? RepairRestorePersonId { get; set; }
            public string RepairRestoreWarehouse { get; set; }
            public string RepairRestoreLastArmAddress { get; set; }
            public string RepairRestoreLastArmKabinet { get; set; }
            public string RepairRestorePersonFio { get; set; }
            public string RepairComment { get; set; }
        }

        private static RepairContext LoadContext(SQLiteConnection conn, SQLiteTransaction trans, int equipmentId)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = trans;
                cmd.CommandText =
                    @"SELECT e.Id, e.InventoryNumber, e.EquipmentType, e.Status, e.PersonId,
                             p.Fio, p.Address, p.Kabinet, e.WarehouseName, e.LastArmAddress, e.LastArmKabinet,
                             e.RepairRestoreStatus, e.RepairRestorePersonId, e.RepairRestoreWarehouse,
                             e.RepairRestoreLastArmAddress, e.RepairRestoreLastArmKabinet,
                             e.RepairComment, rp.Fio
                      FROM Equipment e
                      LEFT JOIN Person p ON p.Id = e.PersonId
                      LEFT JOIN Person rp ON rp.Id = e.RepairRestorePersonId
                      WHERE e.Id = @id";
                cmd.Parameters.AddWithValue("@id", equipmentId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return null;
                    return new RepairContext
                    {
                        Id = r.GetInt32(0),
                        InventoryNumber = Str(r, 1),
                        EquipmentType = Str(r, 2),
                        Status = Str(r, 3),
                        PersonId = r.IsDBNull(4) ? (int?)null : r.GetInt32(4),
                        PersonFio = Str(r, 5),
                        PersonAddress = Str(r, 6),
                        PersonKabinet = Str(r, 7),
                        WarehouseName = Str(r, 8),
                        LastArmAddress = Str(r, 9),
                        LastArmKabinet = Str(r, 10),
                        RepairRestoreStatus = Str(r, 11),
                        RepairRestorePersonId = r.IsDBNull(12) ? (int?)null : r.GetInt32(12),
                        RepairRestoreWarehouse = Str(r, 13),
                        RepairRestoreLastArmAddress = Str(r, 14),
                        RepairRestoreLastArmKabinet = Str(r, 15),
                        RepairRestorePersonFio = Str(r, 17),
                        RepairComment = Str(r, 16)
                    };
                }
            }
        }

        private static void CaptureRestore(RepairContext ctx, out string restoreStatus, out int? restorePersonId,
            out string restoreWarehouse, out string restoreAddr, out string restoreKab)
        {
            restoreStatus = ctx.Status ?? "";
            restorePersonId = ctx.PersonId;
            restoreWarehouse = ctx.WarehouseName ?? "";
            if (restoreStatus == EquipmentStatuses.OnArm)
            {
                restoreAddr = ctx.PersonAddress ?? "";
                restoreKab = ctx.PersonKabinet ?? "";
            }
            else
            {
                restoreAddr = ctx.LastArmAddress ?? "";
                restoreKab = ctx.LastArmKabinet ?? "";
                if (restoreStatus == EquipmentStatuses.OnWarehouse && string.IsNullOrWhiteSpace(restoreAddr))
                    restoreAddr = ctx.WarehouseName ?? "";
            }
        }

        internal static string FormatRestoreAddress(string restoreStatus, string restoreAddr, string restoreWarehouse,
            string restorePersonFio)
        {
            if (restoreStatus == EquipmentStatuses.OnArm)
                return string.IsNullOrWhiteSpace(restoreAddr) ? restorePersonFio ?? "" : restoreAddr.Trim();
            if (restoreStatus == EquipmentStatuses.OnWarehouse)
                return string.IsNullOrWhiteSpace(restoreAddr)
                    ? MovementLogWriter.FormatWarehouse(restoreWarehouse)
                    : restoreAddr.Trim();
            return EquipmentAdminService.FormatDispositionDash(restoreAddr);
        }

        private static string FormatRestoreKabinet(string restoreStatus, string restoreKab, string restoreWarehouse,
            string restorePersonFio)
        {
            if (restoreStatus == EquipmentStatuses.OnWarehouse)
                return string.IsNullOrWhiteSpace(restoreKab) ? restoreWarehouse ?? "" : restoreKab.Trim();
            return EquipmentAdminService.FormatDispositionDash(restoreKab);
        }

        internal static string FormatCurrentLocation(string status, string warehouseName, string personFio,
            string personKabinet, string personAddress, string lastArmAddress, string lastArmKabinet)
        {
            if (status == EquipmentStatuses.InRepair) return RepairLocationLabel;
            if (status == EquipmentStatuses.OnWarehouse)
                return MovementLogWriter.FormatWarehouse(warehouseName);
            if (status == EquipmentStatuses.OnArm)
            {
                if (!string.IsNullOrWhiteSpace(personFio)) return personFio.Trim();
                return string.IsNullOrWhiteSpace(personAddress) ? "" : personAddress.Trim();
            }

            if (!string.IsNullOrWhiteSpace(lastArmAddress)) return lastArmAddress.Trim();
            if (!string.IsNullOrWhiteSpace(personFio)) return personFio.Trim();
            return EquipmentStatusLabels.ToRussian(status);
        }

        private static string Str(SQLiteDataReader r, int i) =>
            r.IsDBNull(i) ? "" : r.GetString(i);
    }
}