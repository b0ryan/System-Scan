using System;
using System.Drawing;
using System.Windows.Forms;
using ComputerScan.Admin.Services;

namespace ComputerScan.Admin.Forms
{
    internal sealed class PersonSelectForm : Form
    {
        private readonly ComboBox _cmb;

        public int? SelectedPersonId
        {
            get
            {
                var item = _cmb.SelectedItem as PersonItem;
                return item?.Id;
            }
        }

        public string SelectedFio
        {
            get
            {
                var item = _cmb.SelectedItem as PersonItem;
                return item?.Fio ?? "";
            }
        }

        public PersonSelectForm(string databasePath, string title, string prompt)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(460, 150);
            MinimumSize = new Size(400, 140);
            Font = new Font("Segoe UI", 9f);
            Padding = new Padding(12);

            var lbl = new Label
            {
                Text = prompt,
                Dock = DockStyle.Top,
                AutoSize = true,
                MaximumSize = new Size(440, 0),
                Padding = new Padding(0, 0, 0, 8)
            };
            _cmb = new ComboBox
            {
                Dock = DockStyle.Top,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Margin = new Padding(0, 0, 0, 8)
            };
            foreach (var p in PersonListQuery.ListActive(databasePath))
                _cmb.Items.Add(new PersonItem(p.Id, p.Fio));
            if (_cmb.Items.Count > 0) _cmb.SelectedIndex = 0;

            var footer = new Panel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(0, 8, 0, 0)
            };
            var cancel = DialogButtons.MakeDialogButton("Отмена", DialogResult.Cancel);
            var ok = DialogButtons.MakeDialogButton("OK", DialogResult.OK);
            AcceptButton = ok;
            CancelButton = cancel;
            footer.Controls.Add(DialogButtons.MakeDialogButtonBar(cancel, ok));

            var body = new Panel { Dock = DockStyle.Fill };
            body.Controls.Add(_cmb);
            body.Controls.Add(lbl);

            Controls.Add(footer);
            Controls.Add(body);

            DialogButtons.AttachAutoSizeOnShown(this);
        }

        private sealed class PersonItem
        {
            public PersonItem(int id, string fio)
            {
                Id = id;
                Fio = fio;
            }

            public int Id { get; }
            public string Fio { get; }

            public override string ToString() => Fio;
        }
    }
}