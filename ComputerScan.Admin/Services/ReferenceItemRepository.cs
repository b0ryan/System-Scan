using System;
using System.Collections.Generic;
using System.Data.SQLite;

namespace ComputerScan.Admin.Services
{
    public static class ReferenceItemRepository
    {
        public static IList<string> GetValues(SQLiteConnection conn, string listName)
        {
            var list = new List<string>();
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    "SELECT Value FROM ReferenceItem WHERE ListName = @n ORDER BY Value COLLATE NOCASE";
                cmd.Parameters.AddWithValue("@n", listName);
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                        list.Add(r.GetString(0));
            }
            return list;
        }

        public static int CountAll(SQLiteConnection conn)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT COUNT(*) FROM ReferenceItem";
                return Convert.ToInt32(cmd.ExecuteScalar());
            }
        }

        public static void Add(SQLiteConnection conn, string listName, string value)
        {
            var v = Normalize(value);
            if (v == null) throw new ArgumentException("Пустое значение.");
            if (Exists(conn, listName, v)) throw new InvalidOperationException("Такое значение уже есть в списке.");
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "INSERT INTO ReferenceItem (ListName, Value) VALUES (@n, @v)";
                cmd.Parameters.AddWithValue("@n", listName);
                cmd.Parameters.AddWithValue("@v", v);
                cmd.ExecuteNonQuery();
            }
        }

        public static void Delete(SQLiteConnection conn, string listName, string value)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "DELETE FROM ReferenceItem WHERE ListName = @n AND Value = @v COLLATE NOCASE";
                cmd.Parameters.AddWithValue("@n", listName);
                cmd.Parameters.AddWithValue("@v", value);
                cmd.ExecuteNonQuery();
            }
        }

        public static void Rename(SQLiteConnection conn, string listName, string oldValue, string newValue)
        {
            var v = Normalize(newValue);
            if (v == null) throw new ArgumentException("Пустое значение.");
            if (string.Equals(oldValue, v, StringComparison.CurrentCultureIgnoreCase)) return;
            if (Exists(conn, listName, v)) throw new InvalidOperationException("Такое значение уже есть в списке.");
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    "UPDATE ReferenceItem SET Value = @nv WHERE ListName = @n AND Value = @ov COLLATE NOCASE";
                cmd.Parameters.AddWithValue("@n", listName);
                cmd.Parameters.AddWithValue("@ov", oldValue);
                cmd.Parameters.AddWithValue("@nv", v);
                if (cmd.ExecuteNonQuery() == 0)
                    throw new InvalidOperationException("Запись не найдена.");
            }
        }

        private static bool Exists(SQLiteConnection conn, string listName, string value)
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText =
                    "SELECT 1 FROM ReferenceItem WHERE ListName = @n AND Value = @v COLLATE NOCASE LIMIT 1";
                cmd.Parameters.AddWithValue("@n", listName);
                cmd.Parameters.AddWithValue("@v", value);
                return cmd.ExecuteScalar() != null;
            }
        }

        private static string Normalize(string value)
        {
            if (value == null) return null;
            var t = value.Trim();
            return t.Length == 0 ? null : t;
        }
    }
}