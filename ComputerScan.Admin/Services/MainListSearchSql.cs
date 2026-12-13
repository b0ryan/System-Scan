using System.Data.SQLite;

namespace ComputerScan.Admin.Services
{
    /// <summary>Поиск по ФИО как по фамилии/слову, без совпадения «Иванов» внутри «Иванович».</summary>
    internal static class MainListSearchSql
    {
        public static void BindContainsFilter(SQLiteCommand cmd, string filter)
        {
            cmd.Parameters.AddWithValue("@f", "%" + (filter ?? "").Trim() + "%");
        }

        public static void BindFioAndContainsFilter(SQLiteCommand cmd, string filter)
        {
            var t = (filter ?? "").Trim();
            BindContainsFilter(cmd, t);
            cmd.Parameters.AddWithValue("@fioStart", t + "%");
            cmd.Parameters.AddWithValue("@fioWord", "% " + t + "%");
        }

        public static string FioWordMatch(string columnExpression) =>
            "(" + columnExpression + " LIKE @fioStart OR " + columnExpression + " LIKE @fioWord)";
    }
}