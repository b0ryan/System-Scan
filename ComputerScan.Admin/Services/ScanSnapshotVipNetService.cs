using System;
using System.Data.SQLite;
using System.Text;
using ComputerScan.Admin.Data;

namespace ComputerScan.Admin.Services
{
    public static class ScanSnapshotVipNetService
    {
        public const string SourceAdmin = "Admin";

        public static void UpdateVipNet(string databasePath, int equipmentId, VipNetSnapshotFields newFields)
        {
            if (newFields == null) throw new ArgumentNullException(nameof(newFields));

            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var trans = conn.BeginTransaction())
            {
                VipNetSnapshotFields old;
                if (!EquipmentDetailQueryTrans.TryLoadVipNetFields(conn, trans, equipmentId, out old))
                    throw new InvalidOperationException("Редактирование ViPNet доступно только для компьютера со снимком.");

                var details = BuildVipNetDetails(old, newFields);
                if (details.Length == 0) return;

                using (var cmd = conn.CreateCommand())
                {
                    cmd.Transaction = trans;
                    cmd.CommandText =
                        @"UPDATE ScanSnapshot SET
                            VipNetNetworkId = @n1, VipNetNodeId = @n2, VipNetNodeName = @n3, VipNetVersion = @n4
                          WHERE EquipmentId = @id";
                    cmd.Parameters.AddWithValue("@n1", newFields.NetworkId ?? "");
                    cmd.Parameters.AddWithValue("@n2", newFields.NodeId ?? "");
                    cmd.Parameters.AddWithValue("@n3", newFields.NodeName ?? "");
                    cmd.Parameters.AddWithValue("@n4", newFields.Version ?? "");
                    cmd.Parameters.AddWithValue("@id", equipmentId);
                    if (cmd.ExecuteNonQuery() == 0)
                        throw new InvalidOperationException("Снимок ПК не найден.");
                }

                if (old.PersonId.HasValue)
                {
                    using (var cmd = conn.CreateCommand())
                    {
                        cmd.Transaction = trans;
                        cmd.CommandText = "UPDATE Person SET VipNetPurpose = @p WHERE Id = @id";
                        cmd.Parameters.AddWithValue("@p", newFields.Purpose ?? "");
                        cmd.Parameters.AddWithValue("@id", old.PersonId.Value);
                        cmd.ExecuteNonQuery();
                    }
                }

                MovementLogWriter.LogPcSnapshot(conn, trans, SourceAdmin, equipmentId, old.InventoryNumber,
                    old.PersonId, details);
                trans.Commit();
            }
        }

        private static string BuildVipNetDetails(VipNetSnapshotFields old, VipNetSnapshotFields neu)
        {
            var sb = new StringBuilder();
            Append(sb, "Номер сети ViPNet", old.NetworkId, neu.NetworkId);
            Append(sb, "Node ID ViPNet", old.NodeId, neu.NodeId);
            Append(sb, "Имя узла ViPNet", old.NodeName, neu.NodeName);
            Append(sb, "Версия ViPNet", old.Version, neu.Version);
            Append(sb, "Назначение ViPNet", old.Purpose, neu.Purpose);
            return sb.ToString();
        }

        private static void Append(StringBuilder sb, string label, string oldVal, string newVal)
        {
            var o = (oldVal ?? "").Trim();
            var n = (newVal ?? "").Trim();
            if (string.Equals(o, n, StringComparison.Ordinal)) return;
            if (sb.Length > 0) sb.Append("; ");
            sb.Append(label).Append(": «").Append(o).Append("» → «").Append(n).Append("»");
        }
    }

    internal static class EquipmentDetailQueryTrans
    {
        public static bool TryLoadVipNetFields(SQLiteConnection conn, SQLiteTransaction trans, int equipmentId,
            out VipNetSnapshotFields fields)
        {
            fields = new VipNetSnapshotFields();
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = trans;
                cmd.CommandText =
                    @"SELECT e.EquipmentType, e.InventoryNumber, e.PersonId,
                             s.VipNetNetworkId, s.VipNetNodeId, s.VipNetNodeName, s.VipNetVersion,
                             p.VipNetPurpose
                      FROM Equipment e
                      LEFT JOIN ScanSnapshot s ON s.EquipmentId = e.Id
                      LEFT JOIN Person p ON p.Id = e.PersonId
                      WHERE e.Id = @id";
                cmd.Parameters.AddWithValue("@id", equipmentId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return false;
                    if (!ReportCharacteristicFormatter.IsComputer(Str(r, 0))) return false;
                    fields.InventoryNumber = Str(r, 1);
                    fields.PersonId = r.IsDBNull(2) ? (int?)null : r.GetInt32(2);
                    fields.NetworkId = Str(r, 3);
                    fields.NodeId = Str(r, 4);
                    fields.NodeName = Str(r, 5);
                    fields.Version = Str(r, 6);
                    fields.Purpose = Str(r, 7);
                    return true;
                }
            }
        }

        private static string Str(SQLiteDataReader r, int i) =>
            r.IsDBNull(i) ? "" : r.GetString(i);
    }
}