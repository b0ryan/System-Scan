using System;
using System.Collections.Generic;
using System.IO;
using ComputerScan.Admin.Models;
using Newtonsoft.Json;

namespace ComputerScan.Admin.Services
{
    public static class ReportTemplateLoader
    {
        public static IList<ReportTemplate> Load(string appDir)
        {
            var path = Path.Combine(appDir, "ReportTemplates", "reports.json");
            if (!File.Exists(path))
                throw new FileNotFoundException("Не найден файл шаблонов отчётов:\n" + path);

            var json = File.ReadAllText(path);
            var list = JsonConvert.DeserializeObject<List<ReportTemplate>>(json);
            if (list == null || list.Count == 0)
                throw new InvalidOperationException("Файл reports.json пуст или неверен.");

            return list;
        }
    }
}