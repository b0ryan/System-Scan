using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;

namespace ComputerScan.Admin.Services
{
    public static class PersonArmIdentity
    {
        public static string NormalizeFio(string fio) => (fio ?? "").Trim();

        public static string NormalizeKabinet(string kabinet) => (kabinet ?? "").Trim();

        public static string NormalizeAddress(string address) => (address ?? "").Trim();

        public static string MakeKey(string fio, string kabinet, string address) =>
            NormalizeFio(fio).ToUpper(CultureInfo.CurrentCulture) + "\u001f" +
            NormalizeKabinet(kabinet).ToUpper(CultureInfo.CurrentCulture) + "\u001f" +
            NormalizeAddress(address).ToUpper(CultureInfo.CurrentCulture);

        public static string MakeKeyFromRecord(ComputerScan.Client.Models.InventoryRecord rec) =>
            MakeKey(rec?.Fio, rec?.Kabinet, rec?.Address);

        public static void EnsureRequiredLocation(string kabinet, string address)
        {
            if (NormalizeKabinet(kabinet).Length == 0)
                throw new ArgumentException("Укажите кабинет.");
            if (NormalizeAddress(address).Length == 0)
                throw new ArgumentException("Укажите адрес.");
        }

        public static bool TripleExists(SQLiteConnection conn, SQLiteTransaction trans, string fio, string kabinet,
            string address, int? excludePersonId)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = trans;
                cmd.CommandText = excludePersonId.HasValue
                    ? @"SELECT 1 FROM Person
                        WHERE Fio = @f AND Kabinet = @k AND Address = @a AND Id <> @id LIMIT 1"
                    : @"SELECT 1 FROM Person
                        WHERE Fio = @f AND Kabinet = @k AND Address = @a LIMIT 1";
                cmd.Parameters.AddWithValue("@f", NormalizeFio(fio));
                cmd.Parameters.AddWithValue("@k", NormalizeKabinet(kabinet));
                cmd.Parameters.AddWithValue("@a", NormalizeAddress(address));
                if (excludePersonId.HasValue)
                    cmd.Parameters.AddWithValue("@id", excludePersonId.Value);
                return cmd.ExecuteScalar() != null;
            }
        }

        public static string AllocateUniqueFio(SQLiteConnection conn, SQLiteTransaction trans, string desiredFio,
            string kabinet, string address, int? excludePersonId)
        {
            var kab = NormalizeKabinet(kabinet);
            var addr = NormalizeAddress(address);
            var desired = NormalizeFio(desiredFio);
            if (desired.Length == 0) throw new ArgumentException("Укажите ФИО.");

            if (!TripleExists(conn, trans, desired, kab, addr, excludePersonId))
                return desired;

            var baseName = StripNumericSuffix(desired);
            var start = baseName.Equals("Вакансия", StringComparison.CurrentCultureIgnoreCase) ? 1 : 2;
            for (var n = start; n < 10000; n++)
            {
                var candidate = baseName + "-" + n;
                if (!TripleExists(conn, trans, candidate, kab, addr, excludePersonId))
                    return candidate;
            }

            throw new InvalidOperationException("Не удалось подобрать уникальное ФИО для АРМ.");
        }

        public static string AllocateUniqueFioInMemory(string desiredFio, string kabinet, string address,
            HashSet<string> usedTriples)
        {
            var kab = NormalizeKabinet(kabinet);
            var addr = NormalizeAddress(address);
            var desired = NormalizeFio(desiredFio);
            var key = MakeKey(desired, kab, addr);
            if (!usedTriples.Contains(key)) return desired;

            var baseName = StripNumericSuffix(desired);
            var start = baseName.Equals("Вакансия", StringComparison.CurrentCultureIgnoreCase) ? 1 : 2;
            for (var n = start; n < 10000; n++)
            {
                var candidate = baseName + "-" + n;
                key = MakeKey(candidate, kab, addr);
                if (!usedTriples.Contains(key)) return candidate;
            }

            throw new InvalidOperationException("Не удалось подобрать уникальное ФИО для АРМ.");
        }

        public static string StripNumericSuffix(string fio)
        {
            var s = NormalizeFio(fio);
            if (s.Length == 0) return s;
            var i = s.LastIndexOf('-');
            if (i <= 0 || i >= s.Length - 1) return s;
            if (!int.TryParse(s.Substring(i + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n))
                return s;
            if (n < 1) return s;
            return s.Substring(0, i).TrimEnd();
        }

        public static string MakeKeyForPerson(SQLiteConnection conn, int personId)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT Fio, Kabinet, Address FROM Person WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", personId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return "";
                    return MakeKey(
                        r.IsDBNull(0) ? "" : r.GetString(0),
                        r.IsDBNull(1) ? "" : r.GetString(1),
                        r.IsDBNull(2) ? "" : r.GetString(2));
                }
            }
        }

        public static string MakeKeyForPerson(SQLiteConnection conn, SQLiteTransaction trans, int personId)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.Transaction = trans;
                cmd.CommandText = "SELECT Fio, Kabinet, Address FROM Person WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", personId);
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return "";
                    return MakeKey(
                        r.IsDBNull(0) ? "" : r.GetString(0),
                        r.IsDBNull(1) ? "" : r.GetString(1),
                        r.IsDBNull(2) ? "" : r.GetString(2));
                }
            }
        }
    }
}