using System;
using System.IO;
using System.Windows.Forms;

namespace ComputerScan.Client.Services
{
    public static class ClientHelpPaths
    {
        public static string ResolveDocsFolder(string appDir)
        {
            var candidates = new[]
            {
                Path.Combine(appDir, "docs"),
                Path.Combine(appDir, "..", "..", "..", "docs"),
                Path.Combine(appDir, "..", "docs")
            };
            foreach (var c in candidates)
            {
                var full = Path.GetFullPath(c);
                if (File.Exists(Path.Combine(full, "Инструкция-приложение-сотрудника.txt")))
                    return full;
            }

            return Path.Combine(appDir, "docs");
        }

        public static string ImagesFolder(string docsFolder) =>
            Path.Combine(docsFolder, "client-help", "images");

        public static string InstructionTextPath(string docsFolder) =>
            Path.Combine(docsFolder, "Инструкция-приложение-сотрудника.txt");

        public static string InstructionPdfPath(string docsFolder) =>
            Path.Combine(docsFolder, "Инструкция-приложение-сотрудника.pdf");

        public static string InstructionDocxPath(string docsFolder) =>
            Path.Combine(docsFolder, "Инструкция-приложение-сотрудника.docx");

        public static string ImagePath(string imagesFolder, int figureNumber)
        {
            var n = figureNumber.ToString("00");
            var path = Path.Combine(imagesFolder, n + ".png");
            if (File.Exists(path)) return path;
            path = Path.Combine(imagesFolder, "image" + figureNumber + ".png");
            return File.Exists(path) ? path : null;
        }

        public static void OpenExternal(string path, IWin32Window owner)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                MessageBox.Show(owner,
                    "Файл не найден:\n" + (path ?? ""), "Справка",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = path,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show(owner, ex.Message, "Справка",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}