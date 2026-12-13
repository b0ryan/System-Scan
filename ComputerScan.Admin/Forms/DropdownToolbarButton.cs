using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ComputerScan.Admin.Forms
{
    /// <summary>Кнопка панели с маленьким шевроном справа (как у выпадающего списка).</summary>
    internal sealed class DropdownToolbarButton : Button
    {
        private static readonly Color ChevronColor = Color.FromArgb(96, 96, 96);

        public DropdownToolbarButton(string caption)
        {
            Text = caption ?? "";
            AutoSize = false;
            AutoEllipsis = false;
            UseCompatibleTextRendering = true;
            UseVisualStyleBackColor = true;
            TextAlign = ContentAlignment.MiddleLeft;
            Padding = new Padding(12, 8, 20, 8);
            Paint += OnPaintChevron;
        }

        private void OnPaintChevron(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var x = ClientSize.Width - 14;
            var y = ClientSize.Height / 2 + 1;
            using (var pen = new Pen(ChevronColor, 1.25f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawLine(pen, x, y - 2, x + 3, y + 1);
                g.DrawLine(pen, x + 3, y + 1, x + 6, y - 2);
            }
        }
    }
}