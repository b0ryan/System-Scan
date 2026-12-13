using System;
using System.Data.SQLite;
using System.IO;
using System.Windows.Forms;

namespace ComputerScan.Admin.Services
{
    /// <summary>
    /// Временная копия БД для второго сеанса (только чтение). Удаляется при выходе из приложения.
    /// </summary>
    public static class DatabaseReadOnlySnapshot
    {
        private static string _copyMainPath;

        public static bool IsActive { get; private set; }

        public static bool TryCreate(string nominalDatabasePath, out string workingCopyPath, out string errorMessage)
        {
            workingCopyPath = null;
            errorMessage = null;
            Release();

            var nominal = DatabaseExclusiveSession.ToNominalPath(nominalDatabasePath);
            if (string.IsNullOrWhiteSpace(nominal))
            {
                errorMessage = "Не указан путь к базе данных.";
                return false;
            }

            var inUse = DatabaseExclusiveSession.ToInUsePath(nominal);
            string sourceMain;
            if (File.Exists(inUse))
                sourceMain = inUse;
            else if (File.Exists(nominal))
                sourceMain = nominal;
            else
            {
                errorMessage = "Файл базы не найден:\n" + nominal;
                return false;
            }

            try
            {
                var tempDir = Path.Combine(Path.GetTempPath(), "ComputerScan");
                Directory.CreateDirectory(tempDir);
                var id = Guid.NewGuid().ToString("N");
                var destMain = Path.Combine(tempDir, "ro_" + id + ".db");
                CopyDatabaseFileSet(sourceMain, destMain);

                var cs = "Data Source=" + destMain + ";Version=3;Mode=ReadOnly;";
                using (var conn = new SQLiteConnection(cs))
                {
                    conn.Open();
                    using (var cmd = conn.CreateCommand())
                    {
                        cmd.CommandText = "SELECT 1;";
                        cmd.ExecuteScalar();
                    }
                }

                _copyMainPath = destMain;
                IsActive = true;
                Data.DatabaseInitializer.ForceReadOnlyConnections = true;
                workingCopyPath = destMain;
                return true;
            }
            catch (Exception ex)
            {
                errorMessage = "Не удалось создать копию базы для чтения:\n" + ex.Message;
                Release();
                return false;
            }
        }

        public static void Release()
        {
            if (!IsActive && string.IsNullOrEmpty(_copyMainPath)) return;

            var pathToDelete = _copyMainPath;
            Data.DatabaseInitializer.ForceReadOnlyConnections = false;
            IsActive = false;
            _copyMainPath = null;

            try
            {
                SQLiteConnection.ClearAllPools();
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
            catch
            {
                // ignore
            }

            if (string.IsNullOrEmpty(pathToDelete)) return;

            if (!TryDeleteDatabaseFileSet(pathToDelete, out var failedPath))
            {
                MessageBox.Show(
                    "Не удалось удалить временную копию базы:\n" + failedPath +
                    "\n\nУдалите файл вручную при необходимости.",
                    "ComputerScan — приложение администратора",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
        }

        private static void CopyDatabaseFileSet(string sourceMain, string destMain)
        {
            File.Copy(sourceMain, destMain, true);
            var dir = Path.GetDirectoryName(sourceMain) ?? "";
            foreach (var suffix in new[] { "-wal", "-shm", "-journal" })
            {
                var src = Path.Combine(dir, Path.GetFileName(sourceMain) + suffix);
                if (!File.Exists(src)) continue;
                var dst = destMain + suffix;
                if (File.Exists(dst)) File.Delete(dst);
                File.Copy(src, dst, true);
            }
        }

        private static bool TryDeleteDatabaseFileSet(string mainPath, out string failedPath)
        {
            failedPath = null;
            try
            {
                if (File.Exists(mainPath))
                    File.Delete(mainPath);
                foreach (var suffix in new[] { "-wal", "-shm", "-journal" })
                {
                    var p = mainPath + suffix;
                    if (!File.Exists(p)) continue;
                    File.Delete(p);
                }

                return true;
            }
            catch (Exception ex)
            {
                failedPath = string.IsNullOrEmpty(ex.Message) ? mainPath : mainPath + "\n" + ex.Message;
                return false;
            }
        }
    }
}