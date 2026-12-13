using System.Windows.Forms;

namespace ComputerScan.Admin.Services
{
    public static class ReadOnlyDatabaseGuard
    {
        private const string Message =
            "Сейчас открыта копия базы только для чтения.\n\nИзменения в базе недоступны. Закройте другой сеанс приложения администратора и откройте базу в обычном режиме.";

        public static bool BlockIfReadOnly(IWin32Window owner, AdminConfig config)
        {
            if (config == null || !config.ReadOnlyDatabaseSnapshot) return false;
            MessageBox.Show(Message, "Только чтение", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return true;
        }
    }
}