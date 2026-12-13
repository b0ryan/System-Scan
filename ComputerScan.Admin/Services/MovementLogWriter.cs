using System;
using System.Data.SQLite;
using System.Globalization;
using ComputerScan.Admin.Models;

namespace ComputerScan.Admin.Services
{
    public static class MovementLogWriter
    {
        public static void LogMove(SQLiteConnection conn, SQLiteTransaction trans, string source,
            long equipmentId, string equipmentType, string inventoryNumber,
            string fromText, string toText, int? fromPersonId, int? toPersonId, string details = null)
        {
            Insert(conn, trans, source, MovementLogEventKind.Move, equipmentId,
                ShortTypeLabel(equipmentType), inventoryNumber,
                fromText ?? "", toText ?? "", details ?? "",
                fromPersonId, toPersonId);
        }

        public static void LogCreated(SQLiteConnection conn, SQLiteTransaction trans, string source,
            long equipmentId, string equipmentType, string inventoryNumber, int? ownerPersonId, string ownerFio,
            string details = "Заведена техника")
        {
            Insert(conn, trans, source, MovementLogEventKind.Created, equipmentId,
                ShortTypeLabel(equipmentType), inventoryNumber,
                "", ownerFio ?? "", details ?? "Заведена техника",
                null, ownerPersonId);
        }

        public static void LogPcSnapshot(SQLiteConnection conn, SQLiteTransaction trans, string source,
            long equipmentId, string inventoryNumber, int? ownerPersonId, string details)
        {
            if (string.IsNullOrWhiteSpace(details)) return;
            Insert(conn, trans, source, MovementLogEventKind.PcSnapshot, equipmentId,
                "Компьютер", inventoryNumber, "", "", details.Trim(),
                null, ownerPersonId);
        }

        public static void LogPersonCard(SQLiteConnection conn, SQLiteTransaction trans, string source,
            int personId, string details)
        {
            if (string.IsNullOrWhiteSpace(details)) return;
            Insert(conn, trans, source, MovementLogEventKind.PersonCard, null,
                "Карточка АРМ", "", "", "", details.Trim(),
                null, personId);
        }

        public static void LogCharacteristic(SQLiteConnection conn, SQLiteTransaction trans, string source,
            long equipmentId, string equipmentType, string inventoryNumber, int? ownerPersonId, string details)
        {
            if (string.IsNullOrWhiteSpace(details)) return;
            Insert(conn, trans, source, MovementLogEventKind.Characteristic, equipmentId,
                ShortTypeLabel(equipmentType), inventoryNumber, "", "", details.Trim(),
                null, ownerPersonId);
        }

        public static string ResolveFromLocation(EquipmentAdminRow row)
        {
            if (row == null) return "";
            if (row.Status == EquipmentStatuses.InRepair)
                return EquipmentRepairService.RepairLocationLabel;
            if (row.Status == EquipmentStatuses.OnWarehouse && !string.IsNullOrWhiteSpace(row.WarehouseName))
                return FormatWarehouse(row.WarehouseName);
            if (row.PersonId.HasValue && !string.IsNullOrWhiteSpace(row.PersonFio))
                return row.PersonFio.Trim();
            return "";
        }

        public static string FormatWarehouse(string name) =>
            string.IsNullOrWhiteSpace(name) ? "" : "склад «" + name.Trim() + "»";

        public static string GetPersonFio(SQLiteConnection conn, SQLiteTransaction trans, int personId)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = trans;
                cmd.CommandText = "SELECT Fio FROM Person WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", personId);
                var o = cmd.ExecuteScalar();
                return o == null || o == DBNull.Value ? "" : o.ToString();
            }
        }

        public static string ShortTypeLabel(string equipmentType)
        {
            if (string.IsNullOrWhiteSpace(equipmentType)) return "Техника";
            var t = equipmentType.Trim();
            if (t.IndexOf("компьютер", StringComparison.CurrentCultureIgnoreCase) >= 0) return "Компьютер";
            if (t.IndexOf("монитор", StringComparison.CurrentCultureIgnoreCase) >= 0) return "Монитор";
            if (t.IndexOf("мфу", StringComparison.CurrentCultureIgnoreCase) >= 0) return "МФУ";
            if (t.IndexOf("принтер", StringComparison.CurrentCultureIgnoreCase) >= 0) return "Принтер";
            return t;
        }

        private static void Insert(SQLiteConnection conn, SQLiteTransaction trans, string source, string kind,
            long? equipmentId, string typeLabel, string inv, string fromText, string toText, string details,
            int? fromPersonId, int? toPersonId)
        {
            var now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            var user = Environment.UserName ?? "";
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = trans;
                cmd.CommandText =
                    @"INSERT INTO EquipmentMovementLog (
                        ChangedAt, ChangedBy, Source, EventKind, EquipmentId,
                        EquipmentTypeLabel, InventoryNumber, FromText, ToText, Details,
                        FromPersonId, ToPersonId)
                      VALUES (@t, @u, @s, @k, @eid, @tp, @inv, @from, @to, @det, @fp, @tpid)";
                cmd.Parameters.AddWithValue("@t", now);
                cmd.Parameters.AddWithValue("@u", user);
                cmd.Parameters.AddWithValue("@s", source);
                cmd.Parameters.AddWithValue("@k", kind);
                cmd.Parameters.AddWithValue("@eid", (object)equipmentId ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@tp", typeLabel ?? "");
                cmd.Parameters.AddWithValue("@inv", inv ?? "");
                cmd.Parameters.AddWithValue("@from", fromText ?? "");
                cmd.Parameters.AddWithValue("@to", toText ?? "");
                cmd.Parameters.AddWithValue("@det", details ?? "");
                cmd.Parameters.AddWithValue("@fp", (object)fromPersonId ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@tpid", (object)toPersonId ?? DBNull.Value);
                cmd.ExecuteNonQuery();
            }
        }
    }
}