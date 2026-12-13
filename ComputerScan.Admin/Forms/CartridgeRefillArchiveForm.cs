using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using ComputerScan.Admin.Data;
using ComputerScan.Admin.Services;

namespace ComputerScan.Admin.Forms
{
    internal sealed class CartridgeRefillArchiveForm : Form
    {
        private readonly string _databasePath;
        private readonly DataGridView _grid;

        public CartridgeRefillArchiveForm(string databasePath)
        {
            _databasePath = databasePath;
            Text = "Архив заявок на заправку";
            MinimumSize = new Size(520, 360);
            ClientSize = new Size(560, 400);
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9f);
            Padding = new Padding(8);

            _grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false,
                MultiSelect = false
            };
            DataGridViewLayoutHelper.ApplyStandardHeaders(_grid);
            _grid.CellDoubleClick += (s, e) => OpenSelected();
            _grid.DataBindingComplete += (s, e) =>
            {
                if (_grid.Columns["Id"] != null) _grid.Columns["Id"].Visible = false;
            };

            var bottom = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                Padding = new Padding(0, 8, 0, 4),
                FlowDirection = FlowDirection.LeftToRight
            };
            var btnOpen = DialogButtons.MakeBarButton("Открыть");
            var btnClose = DialogButtons.MakeBarButton("Закрыть");
            btnOpen.Click += (s, e) => OpenSelected();
            btnClose.Click += (s, e) => Close();
            bottom.Controls.Add(btnOpen);
            bottom.Controls.Add(btnClose);

            Controls.Add(_grid);
            Controls.Add(bottom);
            Reload();
            DialogButtons.AttachAutoSizeOnShown(this);
        }

        private void Reload()
        {
            var t = new System.Data.DataTable();
            t.Columns.Add("Id", typeof(long));
            t.Columns.Add("Дата", typeof(string));
            t.Columns.Add("Адрес", typeof(string));
            t.Columns.Add("Картриджей", typeof(int));
            using (var conn = DatabaseInitializer.Open(_databasePath))
            {
                foreach (var row in CartridgeRefillRepository.ListArchivedRequests(conn))
                    t.Rows.Add(row.Id, FormatWhen(row.CreatedAt), row.Address, row.TotalQuantity);
            }

            _grid.DataSource = t;
        }

        private static string FormatWhen(string stored)
        {
            if (DateTime.TryParseExact(stored, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var dt))
                return dt.ToString("dd.MM.yyyy HH:mm");
            return stored ?? "";
        }

        private void OpenSelected()
        {
            if (_grid.CurrentRow == null) return;
            var idObj = _grid.CurrentRow.Cells["Id"].Value;
            if (idObj == null || idObj == DBNull.Value) return;
            var id = Convert.ToInt64(idObj);
            CartridgeRefillRequestDetail detail;
            using (var conn = DatabaseInitializer.Open(_databasePath))
                detail = CartridgeRefillRepository.GetArchivedRequest(conn, id);
            if (detail == null)
            {
                MessageBox.Show("Заявка не найдена.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using (var dlg = new CartridgeRefillArchiveDetailForm(detail))
                dlg.ShowDialog(this);
        }

    }
}