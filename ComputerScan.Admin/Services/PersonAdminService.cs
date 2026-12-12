using System;
using System.Data.SQLite;
using System.Globalization;
using System.Text;
using ComputerScan.Admin.Data;
using ComputerScan.Admin.Models;

namespace ComputerScan.Admin.Services
{
    public sealed class PersonCardRow
    {
        public int Id { get; set; }
        public string Fio { get; set; }
        public string Kabinet { get; set; }
        public string Address { get; set; }
        public bool IsArchived { get; set; }
    }

    public static class PersonAdminService
    {
        public const string SourceAdmin = "Admin";

        public static PersonCardRow Load(string databasePath, int personId)
        {
            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    "SELECT Fio, Kabinet, Address, COALESCE(IsArchived, 0) FROM Person WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", personId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return null;
                    return new PersonCardRow
                    {
                        Id = personId,
                        Fio = Str(r, 0),
                        Kabinet = Str(r, 1),
                        Address = Str(r, 2),
                        IsArchived = r.GetInt32(3) != 0
                    };
                }
            }
        }

        public static void UpdateCard(string databasePath, int personId, string fio, string kabinet, string address)
        {
            PersonArmIdentity.EnsureRequiredLocation(kabinet, address);
            var newFioInput = NormalizeRequired(fio, "Укажите ФИО.");
            var newKab = PersonArmIdentity.NormalizeKabinet(kabinet);
            var newAddr = PersonArmIdentity.NormalizeAddress(address);

            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var trans = conn.BeginTransaction())
            {
                var old = LoadInTransaction(conn, trans, personId);
                if (old == null) throw new InvalidOperationException("Сотрудник не найден.");
                if (old.IsArchived)
                    throw new InvalidOperationException("Карточка в архиве — сначала восстановите сотрудника.");

                var newFio = PersonArmIdentity.AllocateUniqueFio(conn, trans, newFioInput, newKab, newAddr, personId);
                var details = BuildCardChangeDetails(old, newFio, newKab, newAddr);
                if (details.Length == 0) return;

                var now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                using (var cmd = conn.CreateCommand())
                {
                    cmd.Transaction = trans;
                    cmd.CommandText =
                        "UPDATE Person SET Fio = @f, Kabinet = @k, Address = @a, UpdatedAt = @u WHERE Id = @id";
                    cmd.Parameters.AddWithValue("@f", newFio);
                    cmd.Parameters.AddWithValue("@k", newKab);
                    cmd.Parameters.AddWithValue("@a", newAddr);
                    cmd.Parameters.AddWithValue("@u", now);
                    cmd.Parameters.AddWithValue("@id", personId);
                    cmd.ExecuteNonQuery();
                }

                MovementLogWriter.LogPersonCard(conn, trans, SourceAdmin, personId, details);
                trans.Commit();
            }
        }

        public static void Archive(string databasePath, int personId)
        {
            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var trans = conn.BeginTransaction())
            {
                var person = LoadInTransaction(conn, trans, personId);
                if (person == null) throw new InvalidOperationException("Сотрудник не найден.");
                if (person.IsArchived) throw new InvalidOperationException("Сотрудник уже в архиве.");

                var now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                using (var cmd = conn.CreateCommand())
                {
                    cmd.Transaction = trans;
                    cmd.CommandText = "UPDATE Person SET IsArchived = 1, UpdatedAt = @u WHERE Id = @id";
                    cmd.Parameters.AddWithValue("@u", now);
                    cmd.Parameters.AddWithValue("@id", personId);
                    cmd.ExecuteNonQuery();
                }

                MoveOnArmToPending(conn, trans, personId, person.Fio, person.Kabinet, person.Address,
                    "Архив АРМ");
                MovementLogWriter.LogPersonCard(conn, trans, SourceAdmin, personId, "АРМ перенесён в архив");
                trans.Commit();
            }
        }

        public static void RestoreFromArchive(string databasePath, int personId)
        {
            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var trans = conn.BeginTransaction())
            {
                var person = LoadInTransaction(conn, trans, personId);
                if (person == null) throw new InvalidOperationException("Сотрудник не найден.");
                if (!person.IsArchived) throw new InvalidOperationException("Сотрудник не в архиве.");

                var now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
                using (var cmd = conn.CreateCommand())
                {
                    cmd.Transaction = trans;
                    cmd.CommandText = "UPDATE Person SET IsArchived = 0, UpdatedAt = @u WHERE Id = @id";
                    cmd.Parameters.AddWithValue("@u", now);
                    cmd.Parameters.AddWithValue("@id", personId);
                    cmd.ExecuteNonQuery();
                }

                MovementLogWriter.LogPersonCard(conn, trans, SourceAdmin, personId, "Восстановлен из архива");
                trans.Commit();
            }
        }

        private static void MoveOnArmToPending(SQLiteConnection conn, SQLiteTransaction trans, int personId,
            string personFio, string kabinet, string address, string moveDetails)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = trans;
                cmd.CommandText =
                    @"SELECT Id, EquipmentType, InventoryNumber FROM Equipment
                      WHERE PersonId = @pid AND Status = @st";
                cmd.Parameters.AddWithValue("@pid", personId);
                cmd.Parameters.AddWithValue("@st", EquipmentStatuses.OnArm);
                var rows = new System.Collections.Generic.List<(long Id, string Type, string Inv)>();
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                        rows.Add((r.GetInt64(0), Str(r, 1), Str(r, 2)));
                }

                foreach (var row in rows)
                    {
                        using (var upd = conn.CreateCommand())
                        {
                            upd.Transaction = trans;
                            upd.CommandText =
                                @"UPDATE Equipment SET Status = @st, LastArmKabinet = @lk, LastArmAddress = @la
                                  WHERE Id = @id";
                            upd.Parameters.AddWithValue("@st", EquipmentStatuses.PendingDisposition);
                            upd.Parameters.AddWithValue("@lk", kabinet ?? "");
                            upd.Parameters.AddWithValue("@la", address ?? "");
                            upd.Parameters.AddWithValue("@id", row.Id);
                            upd.ExecuteNonQuery();
                        }

                    MovementLogWriter.LogMove(conn, trans, SourceAdmin, row.Id, row.Type, row.Inv,
                        personFio ?? "", "", personId, null, moveDetails);
                }
            }
        }

        private static PersonCardRow LoadInTransaction(SQLiteConnection conn, SQLiteTransaction trans, int personId)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = trans;
                cmd.CommandText =
                    "SELECT Fio, Kabinet, Address, COALESCE(IsArchived, 0) FROM Person WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", personId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return null;
                    return new PersonCardRow
                    {
                        Id = personId,
                        Fio = Str(r, 0),
                        Kabinet = Str(r, 1),
                        Address = Str(r, 2),
                        IsArchived = r.GetInt32(3) != 0
                    };
                }
            }
        }

        private static string BuildCardChangeDetails(PersonCardRow old, string fio, string kab, string addr)
        {
            var sb = new StringBuilder();
            AppendFieldChange(sb, "ФИО", old.Fio, fio);
            AppendFieldChange(sb, "Кабинет", old.Kabinet, kab);
            AppendFieldChange(sb, "Адрес", old.Address, addr);
            return sb.ToString();
        }

        private static void AppendFieldChange(StringBuilder sb, string label, string oldVal, string newVal)
        {
            var o = (oldVal ?? "").Trim();
            var n = (newVal ?? "").Trim();
            if (string.Equals(o, n, StringComparison.Ordinal)) return;
            if (sb.Length > 0) sb.Append("; ");
            sb.Append(label).Append(": «").Append(o).Append("» → «").Append(n).Append("»");
        }

        private static string NormalizeRequired(string value, string message)
        {
            var s = (value ?? "").Trim();
            if (s.Length == 0) throw new ArgumentException(message);
            return s;
        }

        private static string Str(SQLiteDataReader r, int i) =>
            r.IsDBNull(i) ? "" : r.GetString(i);
    }
}