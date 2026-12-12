using System;
using System.Windows.Forms;
using ComputerScan.Client.Forms;

namespace ComputerScan.Client
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}