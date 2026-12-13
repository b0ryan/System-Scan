using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using ComputerScan.Admin.Services;

namespace ComputerScan.Admin.Forms
{
    internal sealed class CartridgeRefillArchiveDetailForm : Form
    {
        public CartridgeRefillArchiveDetailForm(CartridgeRefillRequestDetail detail)
        {
            Text = "Заявка на заправку";
            MinimumSize = new Size(640, 480);
            ClientSize = new Size(720, 520);
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9f);
            Padding = new Padding(12);

            var when = FormatWhen(detail.CreatedAt);
            var header = new Label
            {
                Text = "Дата: " + when + "    Адрес: " + (detail.Address ?? "") + "    Итого: " + detail.TotalQuantity +
                       " шт.",
                Dock = DockStyle.Top,
                AutoSize = true,
                Padding = new Padding(0, 0, 0, 8)
            };

            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                SplitterDistance = 200
            };

            var requestBox = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Dock = DockStyle.Fill,
                Font = new Font("Consolas", 9f),
                Text = detail.RequestText ?? ""
            };
            var requestHost = new GroupBox { Text = "Текст запроса", Dock = DockStyle.Fill, Padding = new Padding(8) };
            requestHost.Controls.Add(requestBox);
            split.Panel1.Controls.Add(requestHost);

            var grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                RowHeadersVisible = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect
            };
            var t = new System.Data.DataTable();
            t.Columns.Add("Инв. №", typeof(string));
            t.Columns.Add("Модель", typeof(string));
            t.Columns.Add("Картридж", typeof(string));
            t.Columns.Add("Аналог", typeof(string));
            t.Columns.Add("Кол-во", typeof(int));
            t.Columns.Add("ФИО", typeof(string));
            foreach (var line in detail.Lines)
                t.Rows.Add(line.PrinterInv, line.PrinterModel, line.CartridgeName, line.CartridgeAnalog, line.Quantity,
                    line.Fio);
            grid.DataSource = t;
            var linesHost = new GroupBox { Text = "Строки заявки", Dock = DockStyle.Fill, Padding = new Padding(8) };
            linesHost.Controls.Add(grid);
            split.Panel2.Controls.Add(linesHost);

            var footer = new Panel { Dock = DockStyle.Bottom, Height = 48 };
            var close = DialogButtons.MakeDialogButton("Закрыть", DialogResult.OK);
            footer.Controls.Add(DialogButtons.MakeDialogButtonBar(close));

            Controls.Add(split);
            Controls.Add(footer);
            Controls.Add(header);
            AcceptButton = close;
            DialogButtons.AttachAutoSizeOnShown(this);
        }

        private static string FormatWhen(string stored)
        {
            if (DateTime.TryParseExact(stored, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var dt))
                return dt.ToString("dd.MM.yyyy HH:mm");
            return stored ?? "";
        }
    }
}