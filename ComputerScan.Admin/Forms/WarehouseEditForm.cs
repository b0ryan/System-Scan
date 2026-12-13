using System;
using System.Drawing;
using System.Windows.Forms;
using ComputerScan.Admin.Data;
using ComputerScan.Admin.Services;

namespace ComputerScan.Admin.Forms
{
    internal sealed class WarehouseEditForm : Form
    {
        private readonly TextBox _txtName;
        private readonly ComboBox _cmbAddress;

        public string WarehouseName => (_txtName.Text ?? "").Trim();
        public string Address => (_cmbAddress.SelectedItem as string ?? _cmbAddress.Text ?? "").Trim();

        public WarehouseEditForm(string databasePath, string title, string warehouseName, string address)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9f);
            AutoScaleMode = AutoScaleMode.Font;
            AutoScaleDimensions = new SizeF(96F, 96F);
            Padding = new Padding(14, 12, 14, 10);
            ClientSize = new Size(480, 220);
            MinimumSize = new Size(420, 200);

            _txtName = new TextBox { Height = 23 };
            _cmbAddress = new ComboBox
            {
                Height = 23,
                DropDownStyle = ComboBoxStyle.DropDownList
            };

            using (var conn = DatabaseInitializer.Open(databasePath))
            {
                foreach (var a in ReferenceItemRepository.GetValues(conn, ReferenceListNames.Address))
                    _cmbAddress.Items.Add(a);
            }

            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 2,
                Margin = Padding.Empty
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 118));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            AddFieldRow(body, 0, "Склад:", _txtName);
            AddFieldRow(body, 1, "Адрес:", _cmbAddress);

            _txtName.Text = warehouseName ?? "";
            SelectAddress(address);

            var footer = new Panel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(0, 14, 0, 2)
            };
            var cancel = DialogButtons.MakeDialogButton("Отмена", DialogResult.Cancel);
            var ok = DialogButtons.MakeDialogButton("OK", DialogResult.OK);
            ok.Click += (s, e) =>
            {
                if (WarehouseName.Length == 0)
                {
                    MessageBox.Show("Укажите название склада.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    DialogResult = DialogResult.None;
                    return;
                }

                if (_cmbAddress.Items.Count == 0)
                {
                    MessageBox.Show("Сначала добавьте адреса на вкладке «Адреса».", Text, MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    DialogResult = DialogResult.None;
                    return;
                }

                if (Address.Length == 0)
                {
                    MessageBox.Show("Выберите адрес из справочника.", Text, MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    DialogResult = DialogResult.None;
                }
            };
            AcceptButton = ok;
            CancelButton = cancel;
            footer.Controls.Add(DialogButtons.MakeDialogButtonBar(cancel, ok));

            Controls.Add(body);
            Controls.Add(footer);
            DialogButtons.AttachAutoSizeOnShown(this);
        }

        private void SelectAddress(string address)
        {
            if (string.IsNullOrWhiteSpace(address) || _cmbAddress.Items.Count == 0) return;
            for (var i = 0; i < _cmbAddress.Items.Count; i++)
            {
                if (string.Equals(_cmbAddress.Items[i]?.ToString(), address.Trim(),
                        StringComparison.CurrentCultureIgnoreCase))
                {
                    _cmbAddress.SelectedIndex = i;
                    return;
                }
            }
        }

        private static void AddFieldRow(TableLayoutPanel grid, int row, string labelText, Control field)
        {
            grid.Controls.Add(new Label
            {
                Text = labelText,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 9, 10, 9),
                UseMnemonic = false
            }, 0, row);
            field.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            field.Margin = new Padding(0, 6, 0, 6);
            grid.Controls.Add(field, 1, row);
        }
    }
}