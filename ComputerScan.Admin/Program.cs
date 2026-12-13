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
            Application.ApplicationExit += (s, e) =>
            {
                DatabaseExclusiveSession.Release();
                DatabaseReadOnlySnapshot.Release();
            };

            var settingsPath = Path.Combine(appDir, "admin.settings");
            var nominalDbBeforeAcquire = DatabaseExclusiveSession.ToNominalPath(
                config.NominalDatabasePath ?? config.DatabasePath);
            var inUseDbBeforeAcquire = DatabaseExclusiveSession.ToInUsePath(nominalDbBeforeAcquire);

            if (!File.Exists(settingsPath) ||
                string.IsNullOrWhiteSpace(nominalDbBeforeAcquire) ||
                (!File.Exists(nominalDbBeforeAcquire) && !File.Exists(inUseDbBeforeAcquire)))
            {
                using (var setup = new DatabaseSetupDialog(appDir))
                {
                    if (setup.ShowDialog() != DialogResult.OK)
                        return;

                    config.DatabasePath = setup.DatabasePath;
                    config.NominalDatabasePath = setup.DatabasePath;
                    config.Save(appDir);
                    config = AdminConfig.Load(appDir);
                }
            }

            var nominalDb = config.NominalDatabasePath ?? config.DatabasePath;
            if (!DatabaseExclusiveSession.TryAcquire(nominalDb, out var workingDbPath, out var dbBusy))
            {
                var offer =
                    (dbBusy ?? "Не удалось открыть базу данных.") +
                    "\n\nОткрыть копию базы только для чтения?\nПри закрытии приложения копия будет удалена.";
                var choice = MessageBox.Show(
                    offer,
                    "ComputerScan — приложение администратора",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button1);
                if (choice != DialogResult.Yes)
                    return;

                if (!DatabaseReadOnlySnapshot.TryCreate(nominalDb, out var readOnlyPath, out var roError))
                {
                    MessageBox.Show(
                        roError ?? "Не удалось открыть копию.",
                        "ComputerScan — приложение администратора",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    return;
                }

                config.NominalDatabasePath = nominalDb;
                config.DatabasePath = readOnlyPath;
                config.ReadOnlyDatabaseSnapshot = true;
            }
            else
            {
                config.DatabasePath = workingDbPath;
                config.NominalDatabasePath = nominalDb;
            }

            if (!config.ReadOnlyDatabaseSnapshot)
            {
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
                    DatabaseExclusiveSession.Release();
                    return;
                }

                if (!DatabaseBackupService.TryCreateStartupBackup(config.DatabasePath, out var backupPath,
                        out var backupError))
                {
                    MessageBox.Show(
                        "Не удалось создать резервную копию базы при запуске:\n" + backupError,
                        "ComputerScan — приложение администратора",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                }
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