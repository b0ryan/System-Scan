using System;
using System.Globalization;

namespace ComputerScan.Admin.Services
{
    public static class ScanDateHelper
    {
        private static readonly string[] Formats =
        {
            "dd.MM.yyyy HH:mm",
            "dd.MM.yyyy H:mm",
            "dd.MM.yyyy"
        };

        public static bool TryParse(string value, out DateTime result)
        {
            result = default;
            if (string.IsNullOrWhiteSpace(value)) return false;
            return DateTime.TryParseExact(value.Trim(), Formats, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out result);
        }

        public static bool IsNewerThan(string candidate, string existing)
        {
            if (string.IsNullOrWhiteSpace(existing)) return true;
            if (string.IsNullOrWhiteSpace(candidate)) return false;
            if (!TryParse(candidate, out var c)) return false;
            if (!TryParse(existing, out var e)) return true;
            return c > e;
        }
    }
}