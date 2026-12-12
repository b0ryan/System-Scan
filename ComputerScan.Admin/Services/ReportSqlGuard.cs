using System;
using System.Text.RegularExpressions;

namespace ComputerScan.Admin.Services
{
    public static class ReportSqlGuard
    {
        private static readonly string[] Forbidden =
        {
            "INSERT", "UPDATE", "DELETE", "DROP", "ALTER", "CREATE", "ATTACH", "DETACH",
            "REINDEX", "VACUUM", "REPLACE", "TRUNCATE", "GRANT", "REVOKE"
        };

        public static void EnsureReadOnlySelect(string sql)
        {
            if (string.IsNullOrWhiteSpace(sql))
                throw new ArgumentException("Пустой SQL-запрос.");

            var t = sql.Trim();
            if (t.IndexOf(';') >= 0)
                throw new InvalidOperationException("Разрешён только один запрос без «;».");

            if (!Regex.IsMatch(t, @"^\s*SELECT\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                throw new InvalidOperationException("Разрешены только запросы SELECT.");

            foreach (var word in Forbidden)
            {
                if (Regex.IsMatch(t, @"\b" + word + @"\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                    throw new InvalidOperationException("Запрещённая операция в запросе: " + word);
            }
        }
    }
}