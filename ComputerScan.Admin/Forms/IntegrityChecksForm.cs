using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using ComputerScan.Admin.Models;
using ComputerScan.Admin.Services;

namespace ComputerScan.Admin.Forms
{
    public sealed class IntegrityChecksForm : Form
    {
        private readonly string _databasePath;
        private readonly DataGridView _grid;
        private readonly Label _lblSummary;
        private readonly RadioButton _rbInv;
        private readonly RadioButton _rbVip;
        private readonly RadioButton _rbBoth;
        private DataTable _table;

        public IntegrityChecksForm(string databasePath)
        {
            _databasePath = databasePath;
            Text = "Проверки целостности";
            MinimumSize = new Size(820, 400);
            ClientSize = new Size(1000, 500);
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9f);

            var filterBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                Padding = new Padding(8, 8, 8, 4),
                WrapContents = true
            };
            filterBar.Controls.Add(new Label
            {
                Text = "Проверять:",
                AutoSize = true,
                Margin = new Padding(0, 6, 8, 0)
            });
            _rbInv = new RadioButton { Text = "Дубликаты инв. №", AutoSize = true };
            _rbVip = new RadioButton { Text = "Дубликаты имени узла ViPNet", AutoSize = true };
            _rbBoth = new RadioButton { Text = "Обе проверки", AutoSize = true, Checked = true };
            foreach (var rb in new[] { _rbInv, _rbVip, _rbBoth })
            {
                rb.Margin = new Padding(0, 4, 16, 0);
                rb.CheckedChanged += (s, e) =>
                {
                    if (((RadioButton)s).Checked) Reload();
                };
            }

            filterBar.Controls.Add(_rbInv);
            filterBar.Controls.Add(_rbVip);
            filterBar.Controls.Add(_rbBoth);

            _lblSummary = new Label
            {
                Dock = DockStyle.Top,
                AutoSize = false,
                Height = 40,
                Padding = new Padding(8, 4, 8, 0),
                Text =
                    "Среди активной техники (не «Списано»). ViPNet: пустые и «Не найдено» не учитываются, регистр игнорируется."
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
            _grid.DataBindingComplete += OnGridBindingComplete;

            var bottom = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                Padding = new Padding(8),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true
            };
            var btnExport = DialogButtons.MakeBarButton("Экспорт в Excel");
            var btnRefresh = DialogButtons.MakeBarButton("Обновить");
            var btnClose = DialogButtons.MakeBarButton("Закрыть");
            btnExport.Click += OnExport;
            btnRefresh.Click += (s, e) => Reload();
            btnClose.DialogResult = DialogResult.Cancel;
            CancelButton = btnClose;
            bottom.Controls.Add(btnExport);
            bottom.Controls.Add(btnRefresh);
            bottom.Controls.Add(btnClose);

            Controls.Add(_grid);
            Controls.Add(bottom);
            Controls.Add(_lblSummary);
            Controls.Add(filterBar);

            DialogButtons.AttachAutoSizeOnShown(this);
            Reload();
        }

        private IntegrityCheckKind GetSelectedKind()
        {
            if (_rbInv.Checked) return IntegrityCheckKind.InventoryNumber;
            if (_rbVip.Checked) return IntegrityCheckKind.VipNetNodeName;
            return IntegrityCheckKind.Both;
        }

        private static void ApplyGridLayout(DataGridView grid)
        {
            grid.EnableHeadersVisualStyles = true;
            grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            var headerH = grid.Font.Height + 16;
            if (headerH < 32) headerH = 32;
            grid.ColumnHeadersHeight = headerH;
            var rowH = grid.Font.Height + 10;
            if (rowH < 26) rowH = 26;
            grid.RowTemplate.MinimumHeight = rowH;
            grid.RowTemplate.Height = rowH;
        }

        private void OnGridBindingComplete(object sender, DataGridViewBindingCompleteEventArgs e)
        {
            if (_grid.Columns.Contains("Id"))
            {
                _grid.Columns["Id"].Visible = false;
                _grid.Columns["Id"].Width = 1;
            }

            if (_grid.Columns.Contains("Тип конфликта"))
                _grid.Columns["Тип конфликта"].FillWeight = 120;
            if (_grid.Columns.Contains("Значение"))
                _grid.Columns["Значение"].FillWeight = 140;
        }

        private void Reload()
        {
            try
            {
                var kind = GetSelectedKind();
                _table = IntegrityChecksQuery.LoadConflicts(_databasePath, kind);
                _grid.DataSource = _table;
                var n = _table.Rows.Count;
                var scope = kind == IntegrityCheckKind.InventoryNumber
                    ? "инв. №"
                    : kind == IntegrityCheckKind.VipNetNodeName
                        ? "имени ViPNet"
                        : "инв. № и ViPNet";
                _lblSummary.Text = n == 0
                    ? "Конфликтов не найдено (" + scope + ")."
                    : "Найдено строк конфликтов: " + n + " (проверка: " + scope + ").";
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OnExport(object sender, EventArgs e)
        {
            if (_table == null)
                return;

            if (_table.Rows.Count == 0)
            {
                if (MessageBox.Show("Конфликтов нет. Всё равно сохранить пустой файл?",
                        Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                    return;
            }

            using (var dlg = new SaveFileDialog
            {
                Filter = "Excel|*.xlsx",
                FileName = "Проверки_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm") + ".xlsx",
                Title = "Сохранить список конфликтов"
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    var export = _table.Copy();
                    if (export.Columns.Contains("Id"))
                        export.Columns.Remove("Id");
                    ReportXlsxExporter.Export(export, dlg.FileName, "Конфликты", null);
                    MessageBox.Show("Сохранено:\n" + dlg.FileName + "\n\nСтрок: " + export.Rows.Count, Text,
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }
    }
}