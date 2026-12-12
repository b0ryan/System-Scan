using System;
using System.Drawing;
using System.Windows.Forms;
using ComputerScan.Admin.Data;
using ComputerScan.Admin.Services;

namespace ComputerScan.Admin.Forms
{
    internal sealed class AddOutOfArmEquipmentForm : Form
    {
        private readonly TextBox _txtInv;
        private readonly ComboBox _cmbType;
        private readonly TextBox _txtModel;
        private readonly TextBox _txtComment;

        public string InventoryNumber => _txtInv.Text.Trim();
        public string EquipmentType => _cmbType.SelectedItem as string ?? _cmbType.Text.Trim();
        public string Characteristics => _txtModel.Text.Trim();
        public string Comment => _txtComment.Text.Trim();

        public AddOutOfArmEquipmentForm(string databasePath)
        {
            Text = "Добавить технику вне состава";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(440, 320);
            Font = new Font("Segoe UI", 9f);

            _txtInv = new TextBox { Dock = DockStyle.Fill };
            _cmbType = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
            using (var conn = DatabaseInitializer.Open(databasePath))
            foreach (var t in ReferenceItemRepository.GetValues(conn, ReferenceListNames.EquipmentType))
                _cmbType.Items.Add(t);
            if (_cmbType.Items.Count > 0) _cmbType.SelectedIndex = 0;

            _txtModel = new TextBox { Dock = DockStyle.Fill, Multiline = true, Height = 72, ScrollBars = ScrollBars.Vertical };
            _txtComment = new TextBox { Dock = DockStyle.Fill, Multiline = true, Height = 56, ScrollBars = ScrollBars.Vertical };

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false
            };
            var cancel = new Button { Text = "Отмена", DialogResult = DialogResult.Cancel, AutoSize = true, MinimumSize = new Size(80, 32) };
            var ok = new Button { Text = "Добавить", DialogResult = DialogResult.OK, AutoSize = true, MinimumSize = new Size(90, 32), Margin = new Padding(8, 0, 0, 0) };
            AcceptButton = ok;
            CancelButton = cancel;
            buttons.Controls.Add(ok);
            buttons.Controls.Add(cancel);

            var tlp = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 5,
                Padding = new Padding(12)
            };
            tlp.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150f));
            tlp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            tlp.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tlp.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tlp.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            tlp.RowStyles.Add(new RowStyle(SizeType.Percent, 40f));
            tlp.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            void AddRow(int row, string caption, Control control)
            {
                var l = new Label
                {
                    Text = caption,
                    AutoSize = true,
                    Anchor = AnchorStyles.Left | AnchorStyles.Top,
                    Padding = new Padding(0, 6, 8, 0)
                };
                control.Dock = DockStyle.Fill;
                tlp.Controls.Add(l, 0, row);
                tlp.Controls.Add(control, 1, row);
            }

            AddRow(0, "Инв. №:", _txtInv);
            AddRow(1, "Тип техники:", _cmbType);
            AddRow(2, "Характеристики:", _txtModel);
            AddRow(3, "Комментарий:", _txtComment);
            tlp.SetColumnSpan(buttons, 2);
            tlp.Controls.Add(buttons, 0, 4);
            tlp.RowStyles[4] = new RowStyle(SizeType.AutoSize);

            Controls.Add(tlp);
        }
    }
}