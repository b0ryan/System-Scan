using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ComputerScan.Admin.Services
{
    public sealed class ClientKitResult
    {
        public string DestinationFolder { get; set; }
        public List<string> CopiedFiles { get; set; } = new List<string>();
    }

    public static class ClientKitService
    {
        public static string FindLatestReferenceCsv(string exportFolder)
        {
            if (string.IsNullOrWhiteSpace(exportFolder) || !Directory.Exists(exportFolder))
                throw new InvalidOperationException("Папка экспорта справочника не найдена. Укажите её в настройках и выполните экспорт.");

            var files = Directory.GetFiles(exportFolder, "справочник_*.csv");
            if (files.Length == 0)
                throw new InvalidOperationException(
                    "В папке нет файла справочник_ДД_ММ_ГГГГ_ЧЧ_ММ.csv. Откройте «Справочник…» и нажмите «Сохранить и экспорт…».");

            return files.OrderByDescending(f => f, StringComparer.OrdinalIgnoreCase).First();
        }

        public static ClientKitResult Assemble(string clientExePath, string referenceCsvPath, string destinationFolder,
            EnvFileValues env)
        {
            if (string.IsNullOrWhiteSpace(clientExePath) || !File.Exists(clientExePath))
                throw new FileNotFoundException("Не найден ComputerScan.Client.exe. Укажите путь в настройках.");
            if (string.IsNullOrWhiteSpace(referenceCsvPath) || !File.Exists(referenceCsvPath))
                throw new FileNotFoundException("Не найден файл справочника для копирования.");
            if (string.IsNullOrWhiteSpace(destinationFolder))
                throw new ArgumentException("Не выбрана папка назначения.");

            if (!Directory.Exists(destinationFolder))
                Directory.CreateDirectory(destinationFolder);

            var kitFolderName = "ComputerScan_" + DateTime.Now.ToString("dd_MM_yyyy_HH_mm");
            var kitDir = Path.Combine(destinationFolder, kitFolderName);
            if (Directory.Exists(kitDir))
                throw new IOException("Папка приложения сотрудника уже существует: " + kitDir);
            Directory.CreateDirectory(kitDir);

            var result = new ClientKitResult { DestinationFolder = kitDir };

            CopyFile(clientExePath, kitDir, result);
            var config = clientExePath + ".config";
            if (File.Exists(config))
                CopyFile(config, kitDir, result);

            var refName = Path.GetFileName(referenceCsvPath);
            var refDest = Path.Combine(kitDir, refName);
            File.Copy(referenceCsvPath, refDest, true);
            result.CopiedFiles.Add(refDest);

            var envPath = Path.Combine(kitDir, ".env");
            File.WriteAllText(envPath, env.FormatFileContent(), new UTF8Encoding(false));
            result.CopiedFiles.Add(envPath);

            CopyClientHelpDocs(clientExePath, kitDir, result);

            return result;
        }

        private static void CopyClientHelpDocs(string clientExePath, string kitDir, ClientKitResult result)
        {
            var clientDir = Path.GetDirectoryName(clientExePath);
            if (string.IsNullOrEmpty(clientDir)) return;

            var docsCandidates = new[]
            {
                Path.Combine(clientDir, "docs"),
                Path.GetFullPath(Path.Combine(clientDir, "..", "..", "..", "docs"))
            };
            string docsSrc = null;
            foreach (var c in docsCandidates)
            {
                if (File.Exists(Path.Combine(c, "Инструкция-приложение-сотрудника.txt")))
                {
                    docsSrc = c;
                    break;
                }
            }

            if (docsSrc == null) return;

            var docsDest = Path.Combine(kitDir, "docs");
            Directory.CreateDirectory(docsDest);
            foreach (var name in new[]
                     {
                         "Инструкция-приложение-сотрудника.txt",
                         "Инструкция-приложение-сотрудника.pdf",
                         "Инструкция-приложение-сотрудника.docx"
                     })
            {
                var src = Path.Combine(docsSrc, name);
                if (!File.Exists(src)) continue;
                var dest = Path.Combine(docsDest, name);
                File.Copy(src, dest, true);
                result.CopiedFiles.Add(dest);
            }

            var imagesSrc = Path.Combine(docsSrc, "client-help", "images");
            if (!Directory.Exists(imagesSrc)) return;
            var imagesDest = Path.Combine(docsDest, "client-help", "images");
            Directory.CreateDirectory(imagesDest);
            foreach (var file in Directory.GetFiles(imagesSrc, "*.png"))
            {
                var dest = Path.Combine(imagesDest, Path.GetFileName(file));
                File.Copy(file, dest, true);
                result.CopiedFiles.Add(dest);
            }
        }

        private static void CopyFile(string source, string destFolder, ClientKitResult result)
        {
            var dest = Path.Combine(destFolder, Path.GetFileName(source));
            File.Copy(source, dest, true);
            result.CopiedFiles.Add(dest);
        }
    }

    public sealed class EnvFileValues
    {
        public string SmbPath { get; set; }
        public string SmbUser { get; set; }
        public string SmbPassword { get; set; }
        public string ServerHost { get; set; }
        public string ServerPort { get; set; }

        public string FormatFileContent()
        {
            var sb = new StringBuilder();
            sb.AppendLine("# ComputerScan.Client");
            sb.AppendLine("SMB_PATH=" + (SmbPath ?? ""));
            sb.AppendLine("SMB_USER=" + (SmbUser ?? ""));
            sb.AppendLine("SMB_PASSWORD=" + (SmbPassword ?? ""));
            sb.AppendLine("SERVER_HOST=" + (ServerHost ?? ""));
            sb.AppendLine("SERVER_PORT=" + (ServerPort ?? ""));
            return sb.ToString();
        }
    }
}