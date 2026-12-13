using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using ComputerScan.Admin.Services;

namespace ComputerScan.Admin.Forms
{
    internal sealed class PersonCardForm : Form
    {
        private readonly TextBox _txtFio;
        private readonly TextBox _txtKabinet;
        private readonly ComboBox _cmbAddress;

        public string Fio => (_txtFio.Text ?? "").Trim();
        public string Kabinet => (_txtKabinet.Text ?? "").Trim();
        public string Address => _cmbAddress.SelectedItem?.ToString()?.Trim() ?? "";

        public PersonCardForm(PersonCardRow row, IList<string> addressOptions)
        {
            Text = "Карточка АРМ";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9f);
            ClientSize = new Size(460, 200);
            Padding = new Padding(12);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 4
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 88));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            _txtFio = MakeField(row?.Fio);
            _txtKabinet = MakeField(row?.Kabinet);
            _cmbAddress = MakeAddressCombo(row?.Address, addressOptions);

            layout.Controls.Add(MakeLabel("ФИО:"), 0, 0);
            layout.Controls.Add(_txtFio, 1, 0);
            layout.Controls.Add(MakeLabel("Кабинет:"), 0, 1);
            layout.Controls.Add(_txtKabinet, 1, 1);
            layout.Controls.Add(MakeLabel("Адрес:"), 0, 2);
            layout.Controls.Add(_cmbAddress, 1, 2);

            var hint = new Label
            {
                Text = "Адрес — из справочника. Например: «Вакансия» при увольнении сотрудника.",
                AutoSize = true,
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(0, 8, 0, 0),
                Dock = DockStyle.Top
            };
            layout.Controls.Add(hint, 1, 3);

            var footer = new Panel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(0, 10, 0, 0)
            };
            var cancel = DialogButtons.MakeDialogButton("Отмена", DialogResult.Cancel);
            var ok = DialogButtons.MakeDialogButton("Сохранить", DialogResult.OK);
            AcceptButton = ok;
            CancelButton = cancel;
            footer.Controls.Add(DialogButtons.MakeDialogButtonBar(cancel, ok));

            Controls.Add(footer);
            Controls.Add(layout);
            DialogButtons.AttachAutoSizeOnShown(this);
        }

        private static Label MakeLabel(string text) =>
            new Label { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 8, 0) };

        private static TextBox MakeField(string value) =>
            new TextBox
            {
                Text = value ?? "",
                Dock = DockStyle.Top,
                Margin = new Padding(0, 3, 0, 6)
            };

        private static ComboBox MakeAddressCombo(string currentValue, IList<string> addressOptions)
        {
            var combo = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Dock = DockStyle.Top,
                Margin = new Padding(0, 3, 0, 6),
                IntegralHeight = false,
                MaxDropDownItems = 16
            };

            var current = (currentValue ?? "").Trim();
            var items = new List<string>();
            if (addressOptions != null)
            {
                foreach (var a in addressOptions)
                {
                    var v = (a ?? "").Trim();
                    if (v.Length == 0) continue;
                    if (!items.Any(x => string.Equals(x, v, StringComparison.OrdinalIgnoreCase)))
                        items.Add(v);
                }
            }

            if (!string.IsNullOrEmpty(current) &&
                !items.Any(x => string.Equals(x, current, StringComparison.OrdinalIgnoreCase)))
                items.Insert(0, current);

            foreach (var v in items)
                combo.Items.Add(v);

            if (items.Count == 0) return combo;

            var pick = string.IsNullOrEmpty(current) ? items[0] : current;
            for (var i = 0; i < combo.Items.Count; i++)
            {
                if (string.Equals(combo.Items[i].ToString(), pick, StringComparison.OrdinalIgnoreCase))
                {
                    combo.SelectedIndex = i;
                    return combo;
                }
            }

            combo.SelectedIndex = 0;
            return combo;
        }
    }
}