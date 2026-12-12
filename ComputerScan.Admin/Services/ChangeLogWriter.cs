using System;
using System.Data.SQLite;
using System.Globalization;

namespace ComputerScan.Admin.Services
{
    public static class ChangeLogWriter
    {
        public static void Write(SQLiteConnection conn, SQLiteTransaction trans, string source, string entityType,
            long entityId, string fieldName, string oldValue, string newValue, string comment = null)
        {
            if (string.Equals(oldValue ?? "", newValue ?? "", StringComparison.Ordinal) && string.IsNullOrEmpty(comment))
                return;

            var now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            var user = Environment.UserName ?? "";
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
                cmd.Parameters.AddWithValue("@f", fieldName);
                cmd.Parameters.AddWithValue("@o", oldValue ?? "");
                cmd.Parameters.AddWithValue("@n", newValue ?? "");
                cmd.Parameters.AddWithValue("@c", comment ?? "");
                cmd.ExecuteNonQuery();
            }
        }
    }
}