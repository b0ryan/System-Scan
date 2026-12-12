using System;
using System.IO;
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
            PrepareNativeSqlite();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            var appDir = AppDomain.CurrentDomain.BaseDirectory;
            var config = AdminConfig.Load(appDir);
            Application.ApplicationExit += (s, e) => DatabaseExclusiveSession.Release();

            if (string.IsNullOrWhiteSpace(config.DatabasePath))
            {
                using (var dlg = new SettingsForm(config, appDir, firstRun: true))
                {
                    if (dlg.ShowDialog() != DialogResult.OK)
                        return;
                    config = AdminConfig.Load(appDir);
                }
            }

            if (!DatabaseExclusiveSession.TryAcquire(config.DatabasePath, out var workingDbPath, out var dbBusy))
            {
                MessageBox.Show(
                    dbBusy ?? "Не удалось открыть базу данных.",
                    "ComputerScan — приложение администратора",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            config.DatabasePath = workingDbPath;

            try
            {
                Data.DatabaseInitializer.EnsureCreated(config.DatabasePath);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Не удалось открыть базу данных:\n" + ex.Message,
                    "ComputerScan — приложение администратора",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            if (!DatabaseBackupService.TryCreateStartupBackup(config.DatabasePath, out var backupPath, out var backupError))
            {
                MessageBox.Show(
                    "Не удалось создать резервную копию базы при запуске:\n" + backupError,
                    "ComputerScan — приложение администратора",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }

            Application.Run(new MainForm(appDir, config));
        }

        /// <summary>
        /// В релизе нативный SQLite лежит в resources\x64 и resources\x86, не рядом с exe.
        /// В папке сборки (bin) библиотеки по-прежнему рядом с exe — переменную не задаём.
        /// </summary>
        private static void PrepareNativeSqlite()
        {
            var resources = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "resources");
            if (File.Exists(Path.Combine(resources, "x64", "SQLite.Interop.dll")) ||
                File.Exists(Path.Combine(resources, "x86", "SQLite.Interop.dll")))
            {
                Environment.SetEnvironmentVariable("PreLoadSQLite_BaseDirectory", resources);
            }
        }
    }
}