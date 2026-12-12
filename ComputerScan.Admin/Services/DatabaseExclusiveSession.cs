using System;
using System.Data.SQLite;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
namespace ComputerScan.Admin.Services
{
    /// <summary>
    /// Пока приложение администратора запущено, рабочий файл БД переименован в *.inuse;
    /// в настройках и для пользователя остаётся исходное имя (inventory.db).
    /// </summary>
    public static class DatabaseExclusiveSession
    {
        public const string InUseSuffix = ".inuse";

        private static Mutex _mutex;
        private static string _nominalPath;
        private static string _workingPath;
        private static bool _held;

        public static string NominalPath => _nominalPath;

        public static bool IsHeld => _held;

        public static string PathForSettings(string currentConfigPath)
        {
            if (_held && !string.IsNullOrEmpty(_nominalPath)) return _nominalPath;
            return ToNominalPath(currentConfigPath);
        }

        public static bool TryAcquire(string nominalPath, out string workingPath, out string errorMessage)
        {
            workingPath = null;
            errorMessage = null;
            nominalPath = Path.GetFullPath(nominalPath ?? "");
            if (nominalPath.Length == 0)
            {
                errorMessage = "Не указан путь к базе данных.";
                return false;
            }

            nominalPath = ToNominalPath(nominalPath);
            var inUsePath = ToInUsePath(nominalPath);

            if (!TryEnterProcessMutex(nominalPath, out errorMessage))
                return false;

            try
            {
                if (File.Exists(nominalPath) && File.Exists(inUsePath))
                {
                    errorMessage =
                        "Обнаружены и «" + Path.GetFileName(nominalPath) + "», и «" + Path.GetFileName(inUsePath) +
                        "». Оставьте один файл (восстановите из папки backup) и запустите снова.";
                    ReleaseMutexOnly();
                    return false;
                }

                if (File.Exists(nominalPath))
                {
                    try
                    {
                        MoveDatabaseFileSet(nominalPath, inUsePath);
                    }
                    catch (IOException ex)
                    {
                        errorMessage = "Не удалось занять базу данных (файл используется другой программой):\n" +
                                       ex.Message +
                                       "\n\nРаботайте с копией из папки backup.";
                        ReleaseMutexOnly();
                        return false;
                    }
                }
                else if (File.Exists(inUsePath))
                {
                    if (IsDatabaseLockedByAnotherProcess(inUsePath))
                    {
                        errorMessage = BuildBusyMessage(nominalPath);
                        ReleaseMutexOnly();
                        return false;
                    }

                    var recover = MessageBox.Show(
                        "Файл «" + Path.GetFileName(inUsePath) +
                        "» остался после предыдущего запуска (приложение администратора могло завершиться с ошибкой).\n\n" +
                        "Восстановить исходное имя «" + Path.GetFileName(nominalPath) +
                        "» и продолжить?\n\n" +
                        "Нажмите «Нет», если приложение администратора уже открыто на этом компьютере — тогда используйте копию из backup.",
                        "ComputerScan — приложение администратора",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Warning,
                        MessageBoxDefaultButton.Button1);
                    if (recover != DialogResult.Yes)
                    {
                        errorMessage = BuildBusyMessage(nominalPath);
                        ReleaseMutexOnly();
                        return false;
                    }

                    try
                    {
                        MoveDatabaseFileSet(inUsePath, nominalPath);
                        MoveDatabaseFileSet(nominalPath, inUsePath);
                    }
                    catch (IOException ex)
                    {
                        errorMessage = "Не удалось восстановить имя базы:\n" + ex.Message;
                        ReleaseMutexOnly();
                        return false;
                    }
                }

                _nominalPath = nominalPath;
                _workingPath = inUsePath;
                _held = true;
                workingPath = inUsePath;
                return true;
            }
            catch
            {
                ReleaseMutexOnly();
                throw;
            }
        }

        public static void Release()
        {
            if (!_held) return;

            try
            {
                SQLiteConnection.ClearAllPools();
                GC.Collect();
                GC.WaitForPendingFinalizers();

                if (File.Exists(_workingPath))
                    MoveDatabaseFileSet(_workingPath, _nominalPath);
            }
            catch
            {
                // Имя файла может остаться .inuse — восстановят при следующем запуске.
            }
            finally
            {
                _held = false;
                _workingPath = null;
                _nominalPath = null;
                ReleaseMutexOnly();
            }
        }

        private static string BuildBusyMessage(string nominalPath)
        {
            return "База данных «" + Path.GetFileName(nominalPath) + "» уже используется " +
                   "(открыта другая копия приложения администратора или файл занят).\n\n" +
                   "Пока сеанс активен, рабочий файл переименован в «" + Path.GetFileName(ToInUsePath(nominalPath)) +
                   "».\n\n" +
                   "Откройте копию из папки backup рядом с базой или дождитесь закрытия приложения администратора.";
        }

        private static bool TryEnterProcessMutex(string nominalPath, out string errorMessage)
        {
            errorMessage = null;
            var name = "Global\\ComputerScan_AdminDb_" + HashPath(nominalPath);
            try
            {
                _mutex = new Mutex(false, name);
                if (_mutex.WaitOne(0, false)) return true;

                errorMessage = BuildBusyMessage(nominalPath);
                _mutex.Dispose();
                _mutex = null;
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                errorMessage = BuildBusyMessage(nominalPath);
                return false;
            }
        }

        private static void ReleaseMutexOnly()
        {
            if (_mutex == null) return;
            try { _mutex.ReleaseMutex(); }
            catch { }
            try { _mutex.Dispose(); }
            catch { }
            _mutex = null;
        }

        private static bool IsDatabaseLockedByAnotherProcess(string path)
        {
            try
            {
                var cs = "Data Source=" + path + ";Version=3;Busy Timeout=500;";
                using (var conn = new SQLiteConnection(cs))
                {
                    conn.Open();
                    using (var cmd = conn.CreateCommand())
                    {
                        cmd.CommandText = "BEGIN IMMEDIATE;";
                        cmd.ExecuteNonQuery();
                        cmd.CommandText = "ROLLBACK;";
                        cmd.ExecuteNonQuery();
                    }
                }

                return false;
            }
            catch (SQLiteException)
            {
                return true;
            }
        }

        private static void MoveDatabaseFileSet(string fromMain, string toMain)
        {
            if (!File.Exists(fromMain))
                return;

            if (File.Exists(toMain))
                throw new IOException("Уже существует: " + toMain);

            var dir = Path.GetDirectoryName(fromMain) ?? "";
            File.Move(fromMain, toMain);
            foreach (var suffix in new[] { "-wal", "-shm", "-journal" })
            {
                var from = Path.Combine(dir, Path.GetFileName(fromMain) + suffix);
                if (!File.Exists(from)) continue;
                var to = Path.Combine(dir, Path.GetFileName(toMain) + suffix);
                if (File.Exists(to)) File.Delete(to);
                File.Move(from, to);
            }
        }

        public static string ToInUsePath(string nominalPath) =>
            ToNominalPath(nominalPath) + InUseSuffix;

        public static string ToNominalPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return path;
            path = Path.GetFullPath(path);
            if (path.EndsWith(InUseSuffix, StringComparison.OrdinalIgnoreCase))
                path = path.Substring(0, path.Length - InUseSuffix.Length);
            return path;
        }

        private static string HashPath(string path)
        {
            using (var sha = SHA256.Create())
            {
                var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(path.ToUpperInvariant()));
                var sb = new StringBuilder(bytes.Length * 2);
                foreach (var b in bytes) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }
    }
}