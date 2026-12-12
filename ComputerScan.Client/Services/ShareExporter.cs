using System;
using System.IO;

namespace ComputerScan.Client.Services
{
    public sealed class ShareExportResult
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public string TargetPath { get; set; }
    }

    public static class ShareExporter
    {
        public static ShareExportResult TryAppendLine(string smbFolderUnc, string csvLine, byte[] lineUtf8Bom)
        {
            var result = new ShareExportResult();
            if (string.IsNullOrWhiteSpace(smbFolderUnc))
            {
                result.Success = false;
                result.Message = "SMB_PATH не задан в .env";
                return result;
            }

            var folder = smbFolderUnc.TrimEnd('\\');
            var target = Path.Combine(folder, "inventory.csv");
            result.TargetPath = target;

            try
            {
                var dir = Path.GetDirectoryName(target);
                if (!File.Exists(target) && !string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    // UNC: Directory.Exists may work when share is reachable
                    if (!Directory.Exists(dir))
                        throw new IOException("Папка недоступна: " + dir);
                }

                var utf8Bom = lineUtf8Bom ?? System.Text.Encoding.UTF8.GetPreamble();
                if (!File.Exists(target))
                {
                    var header = string.Join(";", InventoryCsvWriter.Headers);
                    var enc = new System.Text.UTF8Encoding(true);
                    File.WriteAllText(target, header + "\r\n" + csvLine + "\r\n", enc);
                }
                else
                {
                    File.AppendAllText(target, csvLine + "\r\n", new System.Text.UTF8Encoding(true));
                }

                result.Success = true;
                result.Message = "Записано: " + target;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.Message = ex.Message;
            }

            return result;
        }
    }
}