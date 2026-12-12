using System;
using System.Drawing;
using System.Windows.Forms;

namespace ComputerScan.Admin.Forms
{
    internal sealed class TextPromptForm : Form
    {
        private readonly TextBox _text;

        public string Value => _text.Text.Trim();

        public TextPromptForm(string title, string prompt, string initial)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(380, 110);
            Font = new Font("Segoe UI", 9f);

            var lbl = new Label
            {
                Text = prompt,
                Location = new Point(12, 12),
                AutoSize = true,
                MaximumSize = new Size(356, 0)
            };
            _text = new TextBox
            {
                Location = new Point(12, 36),
                Width = 356,
                Text = initial ?? ""
            };
            var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(192, 68), Size = new Size(80, 28) };
            var cancel = new Button { Text = "Отмена", DialogResult = DialogResult.Cancel, Location = new Point(288, 68), Size = new Size(80, 28) };
            AcceptButton = ok;
            CancelButton = cancel;
            Controls.Add(lbl);
            Controls.Add(_text);
            Controls.Add(ok);
            Controls.Add(cancel);
        }
    }
}