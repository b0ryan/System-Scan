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
            Font = new Font("Segoe UI", 9f);
            Padding = new Padding(12);
            ClientSize = new Size(420, 165);
            MinimumSize = new Size(340, 130);

            const int gapAfterLabel = 14;
            var fieldH = Math.Max(28, TextRenderer.MeasureText("Mg", Font).Height + 10);

            var lbl = new Label
            {
                Text = prompt,
                AutoSize = true,
                MaximumSize = new Size(ClientSize.Width - Padding.Horizontal, 0),
                Dock = DockStyle.Top
            };
            var labelGap = new Panel
            {
                Dock = DockStyle.Top,
                Height = gapAfterLabel
            };
            _text = new TextBox
            {
                Text = initial ?? "",
                Dock = DockStyle.Top,
                Height = fieldH
            };

            var body = new Panel { Dock = DockStyle.Fill };
            body.Controls.Add(_text);
            body.Controls.Add(labelGap);
            body.Controls.Add(lbl);

            var footer = new Panel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(0, 12, 0, 0)
            };
            var cancel = DialogButtons.MakeDialogButton("Отмена", DialogResult.Cancel);
            var ok = DialogButtons.MakeDialogButton("OK", DialogResult.OK);
            AcceptButton = ok;
            CancelButton = cancel;
            footer.Controls.Add(DialogButtons.MakeDialogButtonBar(cancel, ok));

            Controls.Add(footer);
            Controls.Add(body);

            DialogButtons.AttachAutoSizeOnShown(this);
            Shown += (s, e) =>
            {
                DialogButtons.RefreshAutoSizedButtons(footer);
                var h = Math.Max(fieldH, ok.Height);
                _text.Height = h;
            };
        }
    }
}