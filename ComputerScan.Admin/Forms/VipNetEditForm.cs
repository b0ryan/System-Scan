using System.Drawing;
using System.Windows.Forms;
using ComputerScan.Admin.Services;

namespace ComputerScan.Admin.Forms
{
    internal sealed class VipNetEditForm : Form
    {
        private readonly TextBox _txtNetwork;
        private readonly TextBox _txtNodeId;
        private readonly TextBox _txtNodeName;
        private readonly TextBox _txtVersion;
        private readonly TextBox _txtPurpose;

        public VipNetSnapshotFields Fields { get; private set; }

        public VipNetEditForm(VipNetSnapshotFields initial)
        {
            Text = "ViPNet — " + (initial?.InventoryNumber ?? "");
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(500, 318);
            MinimumSize = new Size(460, 300);
            Font = new Font("Segoe UI", 9f);
            Padding = new Padding(12);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 6
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            for (var i = 0; i < 6; i++)
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            _txtNetwork = MakeBox(initial?.NetworkId);
            _txtNodeId = MakeBox(initial?.NodeId);
            _txtNodeName = MakeBox(initial?.NodeName);
            _txtVersion = MakeBox(initial?.Version);
            _txtPurpose = MakeBox(initial?.Purpose);

            AddRow(layout, 0, "Номер сети ViPNet", _txtNetwork);
            AddRow(layout, 1, "Node ID ViPNet", _txtNodeId);
            AddRow(layout, 2, "Имя узла ViPNet", _txtNodeName);
            AddRow(layout, 3, "Версия ViPNet", _txtVersion);
            AddRow(layout, 4, "Назначение ViPNet", _txtPurpose);

            var hint = new Label
            {
                Text = "Назначение хранится в карточке Person (АРМ на технике).",
                AutoSize = true,
                ForeColor = SystemColors.GrayText,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 8, 0, 0)
            };
            layout.SetColumnSpan(hint, 2);
            layout.Controls.Add(hint, 0, 5);

            var footer = new Panel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(0, 12, 0, 4)
            };
            var cancel = DialogButtons.MakeDialogButton("Отмена", DialogResult.Cancel);
            var ok = DialogButtons.MakeDialogButton("Сохранить", DialogResult.OK);
            ok.Click += (s, e) =>
            {
                Fields = new VipNetSnapshotFields
                {
                    InventoryNumber = initial?.InventoryNumber,
                    PersonId = initial?.PersonId,
                    NetworkId = _txtNetwork.Text.Trim(),
                    NodeId = _txtNodeId.Text.Trim(),
                    NodeName = _txtNodeName.Text.Trim(),
                    Version = _txtVersion.Text.Trim(),
                    Purpose = _txtPurpose.Text.Trim()
                };
            };
            AcceptButton = ok;
            CancelButton = cancel;
            footer.Controls.Add(DialogButtons.MakeDialogButtonBar(cancel, ok));

            Controls.Add(footer);
            Controls.Add(layout);

            DialogButtons.AttachAutoSizeOnShown(this);
        }

        private static TextBox MakeBox(string value) =>
            new TextBox { Text = value ?? "", Dock = DockStyle.Top, Margin = new Padding(0, 3, 0, 6) };

        private static void AddRow(TableLayoutPanel layout, int row, string label, Control ctrl)
        {
            layout.Controls.Add(new Label
            {
                Text = label,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 6, 8, 0)
            }, 0, row);
            layout.Controls.Add(ctrl, 1, row);
        }
    }
}