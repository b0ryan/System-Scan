using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ComputerScan.Client.Services
{
    public sealed class ReferenceBook
    {
        public List<string> EquipmentTypes { get; set; }
        public List<string> Addresses { get; set; }
        public string FilePath { get; set; }

        public ReferenceBook()
        {
            EquipmentTypes = new List<string>();
            Addresses = new List<string>();
        }
    }

    public static class ReferenceBookService
    {
        public static ReferenceBook LoadFromAppDirectory(string baseDir)
        {
            var book = new ReferenceBook();
            var file = FindNewestReferenceFile(baseDir);
            if (file == null) return book;

            book.FilePath = file;
            var types = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
            var addresses = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);

            foreach (var line in File.ReadAllLines(file, Encoding.UTF8))
            {
                var t = line.Trim();
                if (t.Length == 0 || t.StartsWith("Список", StringComparison.OrdinalIgnoreCase)) continue;
                var parts = t.Split(';');
                if (parts.Length < 2) continue;
                var list = parts[0].Trim();
                var val = parts[1].Trim();
                if (val.Length == 0) continue;
                if (list.Equals("Тип техники", StringComparison.CurrentCultureIgnoreCase))
                    types.Add(val);
                else if (list.Equals("Адрес отделения", StringComparison.CurrentCultureIgnoreCase))
                    addresses.Add(val);
            }

            book.EquipmentTypes = types.OrderBy(x => x).ToList();
            book.Addresses = addresses.OrderBy(x => x).ToList();
            return book;
        }

        private static string FindNewestReferenceFile(string baseDir)
        {
            if (!Directory.Exists(baseDir)) return null;
            var files = Directory.GetFiles(baseDir, "справочник_*.csv");
            if (files.Length > 0)
                return files.OrderByDescending(f => f, StringComparer.OrdinalIgnoreCase).First();

            var example = Path.Combine(baseDir, "справочник.example.csv");
            return File.Exists(example) ? example : null;
        }
    }
}