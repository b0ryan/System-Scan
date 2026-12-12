using System;
using System.Windows.Forms;
using ComputerScan.Admin.Forms;
using ComputerScan.Admin.Services;

namespace ComputerScan.Admin
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            var appDir = AppDomain.CurrentDomain.BaseDirectory;
            var config = AdminConfig.Load(appDir);

            if (string.IsNullOrWhiteSpace(config.DatabasePath))
            {
                using (var dlg = new SettingsForm(config, appDir, firstRun: true))
                {
                    if (dlg.ShowDialog() != DialogResult.OK)
                        return;
                    config = AdminConfig.Load(appDir);
                }
            }

            try
            {
                Data.DatabaseInitializer.EnsureCreated(config.DatabasePath);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Не удалось открыть базу данных:\n" + ex.Message,
                    "ComputerScan — администрирование",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            if (!DatabaseBackupService.TryCreateStartupBackup(config.DatabasePath, out var backupPath, out var backupError))
            {
                MessageBox.Show(
                    "Не удалось создать резервную копию базы при запуске:\n" + backupError,
                    "ComputerScan — администрирование",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }

            Application.Run(new MainForm(appDir, config));
        }
    }
}