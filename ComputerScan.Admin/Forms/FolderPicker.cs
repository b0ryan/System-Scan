using System;
using System.IO;
using System.Windows.Forms;
using Ookii.Dialogs.WinForms;

namespace ComputerScan.Admin.Forms
{
    internal static class FolderPicker
    {
        public static bool TryPick(IWin32Window owner, string title, string initialPath, bool allowNewFolder,
            out string selectedPath)
        {
            selectedPath = null;

            using (var dlg = new VistaFolderBrowserDialog())
            {
                dlg.Description = title;
                dlg.UseDescriptionForTitle = true;
                dlg.ShowNewFolderButton = allowNewFolder;

                var start = NormalizeInitial(initialPath);
                if (!string.IsNullOrEmpty(start))
                    dlg.SelectedPath = start;

                if (dlg.ShowDialog(owner) != DialogResult.OK) return false;

                selectedPath = dlg.SelectedPath;
                return !string.IsNullOrWhiteSpace(selectedPath);
            }
        }

        private static string NormalizeInitial(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            var t = path.Trim().TrimEnd('\\');
            if (t.StartsWith(@"\\"))
            {
                if (Directory.Exists(t)) return t;
                var idx = t.LastIndexOf('\\');
                if (idx > 1)
                {
                    var parent = t.Substring(0, idx);
                    if (Directory.Exists(parent)) return parent;
                }
                return null;
            }

            if (Directory.Exists(t)) return t;
            var dir = Path.GetDirectoryName(t);
            return !string.IsNullOrEmpty(dir) && Directory.Exists(dir) ? dir : null;
        }
    }
}