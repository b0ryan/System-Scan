using System;
using System.Data;
using System.Data.SQLite;
using System.Globalization;
using ComputerScan.Admin.Data;
using ComputerScan.Admin.Models;

namespace ComputerScan.Admin.Services
{
    public sealed class EquipmentAdminRow
    {
        public int Id { get; set; }
        public string InventoryNumber { get; set; }
        public string EquipmentType { get; set; }
        public string Model { get; set; }
        public string Status { get; set; }
        public int? PersonId { get; set; }
        public string PersonFio { get; set; }
        public string WarehouseName { get; set; }
        public string DispositionNote { get; set; }
        public string LastSeenScanDate { get; set; }
    }

    public static class EquipmentAdminService
    {
        public const string SourceAdmin = "Admin";

        /// <summary>Техника вне состава АРМ: очередь разбора и уже на складе.</summary>
        public static DataTable LoadDispositionQueue(string databasePath)
        {
            var table = new DataTable();
            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    @"SELECT e.Id, e.InventoryNumber, e.EquipmentType, e.Model, e.SnapshotDetail,
                             e.Status, e.LastArmAddress, e.LastArmKabinet, e.WarehouseName,
                             e.DispositionNote, p.Fio, e.LastSeenScanDate
                      FROM Equipment e
                      LEFT JOIN Person p ON p.Id = e.PersonId
                      WHERE e.Status IN (@st1, @st2)
                      ORDER BY e.LastSeenScanDate DESC, e.InventoryNumber";
                cmd.Parameters.AddWithValue("@st1", EquipmentStatuses.PendingDisposition);
                cmd.Parameters.AddWithValue("@st2", EquipmentStatuses.OnWarehouse);
                using (var r = cmd.ExecuteReader())
                    FillDispositionQueueTable(table, r);
            }

            return table;
        }

        private static void FillDispositionQueueTable(DataTable table, SQLiteDataReader r)
        {
            table.Columns.Add("Id", typeof(int));
            table.Columns.Add("Инв. №", typeof(string));
            table.Columns.Add("Тип", typeof(string));
            table.Columns.Add("Характеристики", typeof(string));
            table.Columns.Add("Статус", typeof(string));
            table.Columns.Add("Адрес", typeof(string));
            table.Columns.Add("Склад", typeof(string));
            table.Columns.Add("Комментарий", typeof(string));
            table.Columns.Add("Было у сотрудника", typeof(string));
            table.Columns.Add("Дата", typeof(string));
            foreach (DataColumn c in table.Columns)
                c.AllowDBNull = true;
            table.Columns["Id"].AllowDBNull = false;

            while (r.Read())
            {
                var status = Str(r, 5);
                var addr = Str(r, 6);
                var kab = Str(r, 7);
                var wh = Str(r, 8);
                table.Rows.Add(
                    r.GetInt32(0),
                    Str(r, 1),
                    Str(r, 2),
                    FormatDispositionCharacteristics(Str(r, 3), Str(r, 4)),
                    FormatDispositionStatus(status),
                    FormatDispositionDash(addr),
                    FormatDispositionLocationColumn(status, kab, wh),
                    Str(r, 9),
                    Str(r, 10),
                    Str(r, 11));
            }
        }

        internal static string FormatDispositionCharacteristics(string model, string snapshotDetail)
        {
            var detail = (snapshotDetail ?? "").Trim();
            if (detail.Length > 0) return detail;
            return model ?? "";
        }

        internal static string FormatDispositionStatus(string status)
        {
            if (status == EquipmentStatuses.PendingDisposition) return "Вне состава";
            if (status == EquipmentStatuses.OnWarehouse) return "На складе";
            return status ?? "";
        }

        internal static string FormatDispositionDash(string value) =>
            string.IsNullOrWhiteSpace(value) ? "—" : value.Trim();

        /// <summary>Колонка «Склад» на вкладке: кабинет, склад или прочерк (приоритет кабинету).</summary>
        internal static string FormatDispositionLocationColumn(string status, string kabinet, string warehouse)
        {
            if (status == EquipmentStatuses.OnWarehouse)
                return FormatDispositionDash(warehouse);
            if (!string.IsNullOrWhiteSpace(kabinet)) return kabinet.Trim();
            if (!string.IsNullOrWhiteSpace(warehouse)) return warehouse.Trim();
            return "—";
        }

        private static string Str(SQLiteDataReader r, int i) =>
            r.IsDBNull(i) ? "" : r.GetString(i);

        public static DataTable LoadPendingDisposition(string databasePath) => LoadDispositionQueue(databasePath);

        public static int CountDispositionQueue(string databasePath)
        {
            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT COUNT(*) FROM Equipment WHERE Status IN (@st1, @st2)";
                cmd.Parameters.AddWithValue("@st1", EquipmentStatuses.PendingDisposition);
                cmd.Parameters.AddWithValue("@st2", EquipmentStatuses.OnWarehouse);
                return Convert.ToInt32(cmd.ExecuteScalar());
            }
        }

        public static int CountPendingDisposition(string databasePath) => CountDispositionQueue(databasePath);

        public static void AddOutOfArmEquipment(string databasePath, string inventoryNumber, string equipmentType,
            string characteristics, string comment)
        {
            var inv = (inventoryNumber ?? "").Trim();
            if (inv.Length == 0) throw new ArgumentException("Укажите инвентарный номер.");
            var type = (equipmentType ?? "").Trim();
            if (type.Length == 0) throw new ArgumentException("Выберите тип техники.");

            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var trans = conn.BeginTransaction())
            {
                string storedInv;
                try
                {
                    storedInv = EquipmentInventoryAllocator.Allocate(inv, type, n =>
                    {
                        using (var exists = conn.CreateCommand())
                        {
                            exists.Transaction = trans;
                            exists.CommandText = "SELECT 1 FROM Equipment WHERE InventoryNumber = @inv LIMIT 1";
                            exists.Parameters.AddWithValue("@inv", n);
                            return exists.ExecuteScalar() != null;
                        }
                    });
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException(ex.Message, ex);
                }

                if (!string.Equals(storedInv, inv, StringComparison.OrdinalIgnoreCase))
                    inv = storedInv;

                var now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
                long equipId;
                using (var cmd = conn.CreateCommand())
                {
                    cmd.Transaction = trans;
                    cmd.CommandText =
                        @"INSERT INTO Equipment (InventoryNumber, PersonId, EquipmentType, Model, Status,
                          DispositionNote, WarehouseName, LastSeenScanDate)
                          VALUES (@inv, NULL, @tp, @md, @st, @note, NULL, @dt)";
                    cmd.Parameters.AddWithValue("@inv", inv);
                    cmd.Parameters.AddWithValue("@tp", type);
                    cmd.Parameters.AddWithValue("@md", characteristics ?? "");
                    cmd.Parameters.AddWithValue("@st", EquipmentStatuses.PendingDisposition);
                    cmd.Parameters.AddWithValue("@note", comment ?? "");
                    cmd.Parameters.AddWithValue("@dt", now);
                    cmd.ExecuteNonQuery();
                    cmd.CommandText = "SELECT last_insert_rowid()";
                    cmd.Parameters.Clear();
                    equipId = (long)cmd.ExecuteScalar();
                }

                var details = "Заведена техника";
                if (!string.IsNullOrWhiteSpace(comment))
                    details += " — " + comment.Trim();
                MovementLogWriter.LogCreated(conn, trans, SourceAdmin, equipId, type, inv, null, "", details);
                trans.Commit();
            }
        }

        public static EquipmentAdminRow Load(string databasePath, int equipmentId)
        {
            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    @"SELECT e.Id, e.InventoryNumber, e.EquipmentType, e.Model, e.Status, e.PersonId,
                             p.Fio, e.WarehouseName, e.DispositionNote, e.LastSeenScanDate
                      FROM Equipment e
                      LEFT JOIN Person p ON p.Id = e.PersonId
                      WHERE e.Id = @id";
                cmd.Parameters.AddWithValue("@id", equipmentId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return null;
                    return ReadRow(r);
                }
            }
        }

        public static void AssignToPerson(string databasePath, int equipmentId, int targetPersonId)
        {
            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var trans = conn.BeginTransaction())
            {
                var row = LoadInTransaction(conn, trans, equipmentId);
                if (row == null) throw new InvalidOperationException("Техника не найдена.");

                using (var cmd = conn.CreateCommand())
                {
                    cmd.Transaction = trans;
                    cmd.CommandText =
                        @"UPDATE Equipment SET PersonId = @pid, Status = @st, WarehouseName = NULL, DispositionNote = NULL
                          WHERE Id = @id";
                    cmd.Parameters.AddWithValue("@pid", targetPersonId);
                    cmd.Parameters.AddWithValue("@st", EquipmentStatuses.OnArm);
                    cmd.Parameters.AddWithValue("@id", equipmentId);
                    if (cmd.ExecuteNonQuery() == 0)
                        throw new InvalidOperationException("Не удалось обновить запись.");
                }

                var toFio = MovementLogWriter.GetPersonFio(conn, trans, targetPersonId);
                MovementLogWriter.LogMove(conn, trans, SourceAdmin, equipmentId, row.EquipmentType, row.InventoryNumber,
                    MovementLogWriter.ResolveFromLocation(row), toFio, row.PersonId, targetPersonId, null);

                trans.Commit();
            }
        }

        public static void MoveToWarehouse(string databasePath, int equipmentId, string warehouseName)
        {
            var wh = NormalizeWarehouse(warehouseName);

            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var trans = conn.BeginTransaction())
            {
                EnsureWarehouseReference(conn, trans, wh);

                var row = LoadInTransaction(conn, trans, equipmentId);
                if (row == null) throw new InvalidOperationException("Техника не найдена.");

                using (var cmd = conn.CreateCommand())
                {
                    cmd.Transaction = trans;
                    cmd.CommandText =
                        @"UPDATE Equipment SET PersonId = NULL, Status = @st, WarehouseName = @wh, DispositionNote = NULL
                          WHERE Id = @id";
                    cmd.Parameters.AddWithValue("@st", EquipmentStatuses.OnWarehouse);
                    cmd.Parameters.AddWithValue("@wh", wh);
                    cmd.Parameters.AddWithValue("@id", equipmentId);
                    if (cmd.ExecuteNonQuery() == 0)
                        throw new InvalidOperationException("Не удалось обновить запись.");
                }

                var fromFio = row.PersonId.HasValue ? row.PersonFio ?? "" : MovementLogWriter.ResolveFromLocation(row);
                MovementLogWriter.LogMove(conn, trans, SourceAdmin, equipmentId, row.EquipmentType, row.InventoryNumber,
                    fromFio, MovementLogWriter.FormatWarehouse(wh), row.PersonId, null, null);

                trans.Commit();
            }
        }

        public static void WriteOff(string databasePath, int equipmentId, string comment)
        {
            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var trans = conn.BeginTransaction())
            {
                var row = LoadInTransaction(conn, trans, equipmentId);
                if (row == null) throw new InvalidOperationException("Техника не найдена.");

                var note = (comment ?? "").Trim();

                using (var cmd = conn.CreateCommand())
                {
                    cmd.Transaction = trans;
                    cmd.CommandText =
                        @"UPDATE Equipment SET PersonId = NULL, Status = @st, WarehouseName = NULL, DispositionNote = @note
                          WHERE Id = @id";
                    cmd.Parameters.AddWithValue("@st", EquipmentStatuses.WrittenOff);
                    cmd.Parameters.AddWithValue("@note", note);
                    cmd.Parameters.AddWithValue("@id", equipmentId);
                    if (cmd.ExecuteNonQuery() == 0)
                        throw new InvalidOperationException("Не удалось обновить запись.");
                }

                MovementLogWriter.LogMove(conn, trans, SourceAdmin, equipmentId, row.EquipmentType, row.InventoryNumber,
                    MovementLogWriter.ResolveFromLocation(row), "Списано", row.PersonId, null, note);

                trans.Commit();
            }
        }

        public static void UpdateModel(string databasePath, int equipmentId, string newModel)
        {
            var model = (newModel ?? "").Trim();
            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var trans = conn.BeginTransaction())
            {
                var row = LoadInTransaction(conn, trans, equipmentId);
                if (row == null) throw new InvalidOperationException("Техника не найдена.");
                if (string.Equals(row.Model ?? "", model, StringComparison.Ordinal)) return;

                using (var cmd = conn.CreateCommand())
                {
                    cmd.Transaction = trans;
                    cmd.CommandText = "UPDATE Equipment SET Model = @m WHERE Id = @id";
                    cmd.Parameters.AddWithValue("@m", model);
                    cmd.Parameters.AddWithValue("@id", equipmentId);
                    cmd.ExecuteNonQuery();
                }

                var details = "Модель: «" + (row.Model ?? "") + "» → «" + model + "»";
                MovementLogWriter.LogCharacteristic(conn, trans, SourceAdmin, equipmentId, row.EquipmentType,
                    row.InventoryNumber, row.PersonId, details);
                trans.Commit();
            }
        }

        public static void UpdateInventoryNumber(string databasePath, int equipmentId, string newInventoryNumber)
        {
            var newInv = (newInventoryNumber ?? "").Trim();
            if (newInv.Length == 0)
                throw new ArgumentException("Инвентарный номер не может быть пустым.");

            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var trans = conn.BeginTransaction())
            {
                var row = LoadInTransaction(conn, trans, equipmentId);
                if (row == null) throw new InvalidOperationException("Техника не найдена.");
                var oldInv = (row.InventoryNumber ?? "").Trim();
                if (string.Equals(oldInv, newInv, StringComparison.Ordinal))
                    return;

                if (InventoryNumberTaken(conn, trans, newInv, equipmentId))
                    throw new InvalidOperationException(
                        "Инв. № «" + newInv + "» уже занят другой единицей техники.");

                var now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                var user = Environment.UserName ?? "";

                using (var hist = conn.CreateCommand())
                {
                    hist.Transaction = trans;
                    hist.CommandText =
                        @"INSERT INTO EquipmentInventoryHistory (
                            EquipmentId, OldInventoryNumber, NewInventoryNumber, ChangedAt, ChangedBy, Source)
                          VALUES (@eid, @old, @new, @t, @u, @s)";
                    hist.Parameters.AddWithValue("@eid", equipmentId);
                    hist.Parameters.AddWithValue("@old", oldInv);
                    hist.Parameters.AddWithValue("@new", newInv);
                    hist.Parameters.AddWithValue("@t", now);
                    hist.Parameters.AddWithValue("@u", user);
                    hist.Parameters.AddWithValue("@s", SourceAdmin);
                    hist.ExecuteNonQuery();
                }

                using (var cmd = conn.CreateCommand())
                {
                    cmd.Transaction = trans;
                    cmd.CommandText = "UPDATE Equipment SET InventoryNumber = @inv WHERE Id = @id";
                    cmd.Parameters.AddWithValue("@inv", newInv);
                    cmd.Parameters.AddWithValue("@id", equipmentId);
                    try
                    {
                        if (cmd.ExecuteNonQuery() == 0)
                            throw new InvalidOperationException("Не удалось обновить запись.");
                    }
                    catch (SQLiteException ex)
                    {
                        if (ex.ResultCode == SQLiteErrorCode.Constraint)
                            throw new InvalidOperationException(
                                "Инв. № «" + newInv + "» уже занят другой единицей техники.", ex);
                        throw;
                    }
                }

                var details = "Инв. №: «" + oldInv + "» → «" + newInv + "»";
                MovementLogWriter.LogCharacteristic(conn, trans, SourceAdmin, equipmentId, row.EquipmentType,
                    newInv, row.PersonId, details);
                trans.Commit();
            }
        }

        private static bool InventoryNumberTaken(SQLiteConnection conn, SQLiteTransaction trans, string inventoryNumber,
            int exceptEquipmentId)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = trans;
                cmd.CommandText = "SELECT Id FROM Equipment WHERE InventoryNumber = @inv AND Id <> @id LIMIT 1";
                cmd.Parameters.AddWithValue("@inv", inventoryNumber);
                cmd.Parameters.AddWithValue("@id", exceptEquipmentId);
                return cmd.ExecuteScalar() != null;
            }
        }

        private static string NormalizeWarehouse(string warehouseName)
        {
            var wh = (warehouseName ?? "").Trim();
            if (wh.Length == 0) throw new ArgumentException("Укажите склад.");
            return wh;
        }

        private static void EnsureWarehouseReference(SQLiteConnection conn, SQLiteTransaction trans, string warehouse)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = trans;
                cmd.CommandText =
                    "SELECT 1 FROM ReferenceItem WHERE ListName = @n AND Value = @v COLLATE NOCASE LIMIT 1";
                cmd.Parameters.AddWithValue("@n", ReferenceListNames.Warehouse);
                cmd.Parameters.AddWithValue("@v", warehouse);
                if (cmd.ExecuteScalar() != null) return;
            }

            using (var ins = conn.CreateCommand())
            {
                ins.Transaction = trans;
                ins.CommandText = "INSERT OR IGNORE INTO ReferenceItem (ListName, Value) VALUES (@n, @v)";
                ins.Parameters.AddWithValue("@n", ReferenceListNames.Warehouse);
                ins.Parameters.AddWithValue("@v", warehouse);
                ins.ExecuteNonQuery();
            }

            WarehouseRefRepository.Upsert(conn, warehouse, "");
        }

        private static EquipmentAdminRow LoadInTransaction(SQLiteConnection conn, SQLiteTransaction trans, int id)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = trans;
                cmd.CommandText =
                    @"SELECT e.Id, e.InventoryNumber, e.EquipmentType, e.Model, e.Status, e.PersonId,
                             p.Fio, e.WarehouseName, e.DispositionNote, e.LastSeenScanDate
                      FROM Equipment e
                      LEFT JOIN Person p ON p.Id = e.PersonId
                      WHERE e.Id = @id";
                cmd.Parameters.AddWithValue("@id", id);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return null;
                    return ReadRow(r);
                }
            }
        }

        private static EquipmentAdminRow ReadRow(SQLiteDataReader r)
        {
            return new EquipmentAdminRow
            {
                Id = r.GetInt32(0),
                InventoryNumber = r.IsDBNull(1) ? "" : r.GetString(1),
                EquipmentType = r.IsDBNull(2) ? "" : r.GetString(2),
                Model = r.IsDBNull(3) ? "" : r.GetString(3),
                Status = r.IsDBNull(4) ? "" : r.GetString(4),
                PersonId = r.IsDBNull(5) ? (int?)null : r.GetInt32(5),
                PersonFio = r.IsDBNull(6) ? "" : r.GetString(6),
                WarehouseName = r.IsDBNull(7) ? "" : r.GetString(7),
                DispositionNote = r.IsDBNull(8) ? "" : r.GetString(8),
                LastSeenScanDate = r.IsDBNull(9) ? "" : r.GetString(9)
            };
        }
    }
}