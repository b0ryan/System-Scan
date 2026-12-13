using System.Drawing;
using System.Windows.Forms;

namespace ComputerScan.Admin.Forms
{
    internal sealed class CartridgeRefillResultForm : Form
    {
        public CartridgeRefillResultForm(string requestText)
        {
            Text = "Запрос на заправку";
            MinimumSize = new Size(420, 280);
            ClientSize = new Size(480, 320);
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9f);
            Padding = new Padding(12);

            var box = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Dock = DockStyle.Fill,
                Font = new Font("Consolas", 9f),
                Text = requestText ?? ""
            };

            var close = DialogButtons.MakeDialogButton("Закрыть", DialogResult.OK);
            var footer = new Panel { Dock = DockStyle.Bottom, Height = 48 };
            footer.Controls.Add(DialogButtons.MakeDialogButtonBar(close));

            Controls.Add(box);
            Controls.Add(footer);
            AcceptButton = close;
            DialogButtons.AttachAutoSizeOnShown(this);
        }
    }
}