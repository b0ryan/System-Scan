using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ComputerScan.Admin.Forms
{
    internal static class TextBoxCueBanner
    {
        private const int EmSetCueBanner = 0x1501;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        public static void Set(TextBox box, string cue)
        {
            if (box == null) return;

            void Apply(object sender, EventArgs e)
            {
                if (box.IsHandleCreated)
                    SendMessage(box.Handle, EmSetCueBanner, IntPtr.Zero, cue ?? "");
            }

            box.HandleCreated += Apply;
            Apply(box, EventArgs.Empty);
        }
    }
}