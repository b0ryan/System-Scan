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
            ClientSize = new Size(440, 120);
            Font = new Font("Segoe UI", 9f);

            var lbl = new Label
            {
                Text = prompt,
                Location = new Point(12, 12),
                AutoSize = true,
                MaximumSize = new Size(416, 0)
            };
            _cmb = new ComboBox
            {
                Location = new Point(12, 36),
                Width = 416,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            foreach (var p in PersonListQuery.ListAll(databasePath))
                _cmb.Items.Add(new PersonItem(p.Id, p.Fio));
            if (_cmb.Items.Count > 0) _cmb.SelectedIndex = 0;

            var ok = new Button
            {
                Text = "OK",
                DialogResult = DialogResult.OK,
                Location = new Point(252, 72),
                Size = new Size(80, 28)
            };
            var cancel = new Button
            {
                Text = "Отмена",
                DialogResult = DialogResult.Cancel,
                Location = new Point(348, 72),
                Size = new Size(80, 28)
            };
            AcceptButton = ok;
            CancelButton = cancel;
            Controls.Add(lbl);
            Controls.Add(_cmb);
            Controls.Add(ok);
            Controls.Add(cancel);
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