using System;
using System.Data;
using System.Data.SQLite;
using ComputerScan.Admin.Data;

namespace ComputerScan.Admin.Services
{
    public static class ReportQueryRunner
    {
        public const int DefaultTimeoutSeconds = 60;

        public static DataTable RunSelect(string databasePath, string sql, int timeoutSeconds = DefaultTimeoutSeconds)
        {
            ReportSqlGuard.EnsureReadOnlySelect(sql);

            var table = new DataTable();
            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = sql.Trim();
                cmd.CommandTimeout = timeoutSeconds;
                using (var r = cmd.ExecuteReader())
                    table.Load(r);
            }
            return table;
        }
    }
}