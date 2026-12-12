using System;
using System.Drawing;
using System.Windows.Forms;
using ComputerScan.Admin.Services;

namespace ComputerScan.Admin.Forms
{
    public sealed class IncompleteArmForm : Form
    {
        private readonly string _databasePath;
        private readonly DataGridView _grid;

        public IncompleteArmForm(string databasePath)
        {
            _databasePath = databasePath;
            Text = "Неполноценные АРМ";
            MinimumSize = new Size(720, 360);
            ClientSize = new Size(900, 420);
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9f);

            var lbl = new Label
            {
                Dock = DockStyle.Top,
                Height = 40,
                Padding = new Padding(8, 8, 8, 0),
                Text =
                    "Сотрудники с техникой «На АРМ», у которых нет компьютера и/или монитора. Исправьте состав вручную (перестановка) или дождитесь корректного CSV."
            };

            _grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                RowHeadersVisible = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                BorderStyle = BorderStyle.Fixed3D
            };
            ApplyGridLayout(_grid);
            _grid.DataBindingComplete += (s, e) =>
            {
                if (_grid.Columns.Contains("Техника на АРМ"))
                    _grid.Columns["Техника на АРМ"].MinimumWidth = 200;
            };

            var bottom = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                Padding = new Padding(8),
                FlowDirection = FlowDirection.LeftToRight
            };
            var btnRefresh = DialogButtons.MakeBarButton("Обновить");
            var btnClose = DialogButtons.MakeBarButton("Закрыть");
            btnClose.DialogResult = DialogResult.Cancel;
            CancelButton = btnClose;
            btnRefresh.Click += (s, e) => Reload();
            bottom.Controls.Add(btnRefresh);
            bottom.Controls.Add(btnClose);

            Controls.Add(_grid);
            Controls.Add(bottom);
            Controls.Add(lbl);
            DialogButtons.AttachAutoSizeOnShown(this);
            Reload();
        }

        private void Reload()
        {
            try
            {
                _grid.DataSource = IncompleteArmQuery.LoadAll(_databasePath);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private static void ApplyGridLayout(DataGridView grid)
        {
            grid.EnableHeadersVisualStyles = true;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            var headerH = grid.Font.Height + 16;
            if (headerH < 32) headerH = 32;
            grid.ColumnHeadersHeight = headerH;
            var rowH = grid.Font.Height + 10;
            if (rowH < 26) rowH = 26;
            grid.RowTemplate.MinimumHeight = rowH;
            grid.RowTemplate.Height = rowH;
        }
    }
}