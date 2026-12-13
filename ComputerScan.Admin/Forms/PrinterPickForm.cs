using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using ComputerScan.Admin.Services;

namespace ComputerScan.Admin.Forms
{
    internal sealed class PrinterPickForm : Form
    {
        private readonly ListBox _list;

        public PrinterPick Selected { get; private set; }

        public PrinterPickForm(IList<PrinterPick> options)
        {
            Text = "Выберите принтер";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(520, 320);
            Font = new Font("Segoe UI", 9f);
            Padding = new Padding(12);

            _list = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
            foreach (var p in options)
                _list.Items.Add(p);
            _list.DisplayMember = "Display";
            if (_list.Items.Count > 0) _list.SelectedIndex = 0;
            _list.DoubleClick += (s, e) => Confirm();

            var footer = new Panel { Dock = DockStyle.Bottom, Height = 48 };
            var cancel = DialogButtons.MakeDialogButton("Отмена", DialogResult.Cancel);
            var ok = DialogButtons.MakeDialogButton("OK", DialogResult.OK);
            ok.Click += (s, e) => Confirm();
            AcceptButton = ok;
            CancelButton = cancel;
            footer.Controls.Add(DialogButtons.MakeDialogButtonBar(cancel, ok));

            Controls.Add(_list);
            Controls.Add(footer);
        }

        private void Confirm()
        {
            Selected = _list.SelectedItem as PrinterPick;
            if (Selected == null)
            {
                DialogResult = DialogResult.None;
                return;
            }

            DialogResult = DialogResult.OK;
        }
    }
}