using System.Drawing;
using System.Windows.Forms;

namespace ComputerScan.Admin.Forms
{
    internal sealed class CartridgeCatalogEditForm : Form
    {
        private readonly TextBox _txtPrinter;
        private readonly TextBox _txtCartridge;
        private readonly TextBox _txtAnalog;

        public string PrinterModel => (_txtPrinter.Text ?? "").Trim();
        public string CartridgeName => (_txtCartridge.Text ?? "").Trim();
        public string CartridgeAnalog => (_txtAnalog.Text ?? "").Trim();

        public CartridgeCatalogEditForm(string printer, string cartridge, string analog, bool editMode)
        {
            Text = editMode ? "Картридж" : "Новая запись каталога";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9f);
            AutoScaleMode = AutoScaleMode.Font;
            AutoScaleDimensions = new SizeF(96F, 96F);
            Padding = new Padding(14, 12, 14, 10);
            ClientSize = new Size(500, 318);
            MinimumSize = new Size(460, 300);

            _txtPrinter = MakeBox(printer);
            _txtCartridge = MakeBox(cartridge);
            _txtAnalog = MakeBox(analog);

            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            body.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var grpPrinter = new GroupBox
            {
                Text = "Модель принтера",
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(10, 8, 10, 10),
                Margin = new Padding(0)
            };
            _txtPrinter.Dock = DockStyle.Top;
            _txtPrinter.Margin = new Padding(2, 4, 2, 2);
            grpPrinter.Controls.Add(_txtPrinter);

            var grpCartridge = new GroupBox
            {
                Text = "Картридж и аналог",
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(10, 8, 10, 10),
                Margin = new Padding(0, 16, 0, 0)
            };
            var cartridgeGrid = MakeTwoColumnGrid();
            AddFieldRow(cartridgeGrid, 0, "Картридж:", _txtCartridge);
            AddFieldRow(cartridgeGrid, 1, "Аналог:", _txtAnalog);
            grpCartridge.Controls.Add(cartridgeGrid);

            body.Controls.Add(grpPrinter, 0, 0);
            body.Controls.Add(grpCartridge, 0, 1);

            var footer = new Panel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(0, 14, 0, 2)
            };
            var cancel = DialogButtons.MakeDialogButton("Отмена", DialogResult.Cancel);
            var ok = DialogButtons.MakeDialogButton("OK", DialogResult.OK);
            AcceptButton = ok;
            CancelButton = cancel;
            footer.Controls.Add(DialogButtons.MakeDialogButtonBar(cancel, ok));

            Controls.Add(body);
            Controls.Add(footer);
            DialogButtons.AttachAutoSizeOnShown(this);
        }

        private static TableLayoutPanel MakeTwoColumnGrid()
        {
            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                RowCount = 2,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 118));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            return grid;
        }

        private static void AddFieldRow(TableLayoutPanel grid, int row, string labelText, TextBox box)
        {
            var lbl = new Label
            {
                Text = labelText,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 9, 10, 9),
                UseMnemonic = false
            };
            box.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            box.Margin = new Padding(0, 6, 0, 6);
            grid.Controls.Add(lbl, 0, row);
            grid.Controls.Add(box, 1, row);
        }

        private static TextBox MakeBox(string value) =>
            new TextBox
            {
                Text = value ?? "",
                Height = 23
            };
    }
}