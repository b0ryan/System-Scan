using System;
using System.Data.SQLite;
using System.IO;
using System.Text;
using ComputerScan.Admin.Data;

namespace ComputerScan.Admin.Services
{
    public static class ReferenceExportService
    {
        public static string ExportForClient(string databasePath, string exportFolder)
        {
            if (string.IsNullOrWhiteSpace(exportFolder))
                throw new ArgumentException("Не указана папка экспорта справочника (настройки).");

            if (!Directory.Exists(exportFolder))
                Directory.CreateDirectory(exportFolder);

            var fileName = "справочник_" + DateTime.Now.ToString("dd_MM_yyyy_HH_mm") + ".csv";
            var fullPath = Path.Combine(exportFolder, fileName);

            using (var conn = DatabaseInitializer.Open(databasePath))
            using (var writer = new StreamWriter(fullPath, false, new UTF8Encoding(true)))
            {
                writer.WriteLine("Список;Значение");
                foreach (var listName in ReferenceListNames.ClientExportLists)
                    foreach (var value in ReferenceItemRepository.GetValues(conn, listName))
                        writer.WriteLine(listName + ";" + value);
            }

            return fullPath;
        }
    }
}