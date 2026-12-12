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
            ClientSize = new Size(400, 130);
            MinimumSize = new Size(320, 120);
            Font = new Font("Segoe UI", 9f);
            Padding = new Padding(12);

            var lbl = new Label
            {
                Text = prompt,
                Dock = DockStyle.Top,
                AutoSize = true,
                MaximumSize = new Size(380, 0),
                Padding = new Padding(0, 0, 0, 8)
            };
            _text = new TextBox
            {
                Dock = DockStyle.Top,
                Text = initial ?? ""
            };

            var footer = new Panel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(0, 10, 0, 0)
            };
            var cancel = DialogButtons.MakeDialogButton("Отмена", DialogResult.Cancel);
            var ok = DialogButtons.MakeDialogButton("OK", DialogResult.OK);
            AcceptButton = ok;
            CancelButton = cancel;
            footer.Controls.Add(DialogButtons.MakeDialogButtonBar(cancel, ok));

            var body = new Panel { Dock = DockStyle.Fill };
            body.Controls.Add(_text);
            body.Controls.Add(lbl);

            Controls.Add(footer);
            Controls.Add(body);

            DialogButtons.AttachAutoSizeOnShown(this);
        }
    }
}