using System;
using System.Drawing;
using System.Windows.Forms;
using ComputerScan.Admin.Services;

namespace ComputerScan.Admin.Forms
{
    public sealed class DispositionForm : Form
    {
        private readonly string _databasePath;
        private readonly bool _readOnlyDb;
        private readonly DataGridView _grid;
        private readonly Label _lblCount;
        private readonly Button _btnAssign;
        private readonly Button _btnWarehouse;
        private readonly Button _btnWriteOff;

        public DispositionForm(string databasePath, bool readOnlyDatabase = false)
        {
            _databasePath = databasePath;
            _readOnlyDb = readOnlyDatabase;

            Text = "Техника вне состава";
            MinimumSize = new Size(1040, 420);
            ClientSize = new Size(1120, 500);
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9f);

            _lblCount = new Label
            {
                Dock = DockStyle.Top,
                AutoSize = false,
                Height = 36,
                Padding = new Padding(8, 8, 8, 0),
                Text = "Техника вне состава АРМ (очередь и склад)"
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
                MultiSelect = false,
                BorderStyle = BorderStyle.Fixed3D
            };
            ApplyGridLayout(_grid);
            _grid.SelectionChanged += (s, e) => UpdateButtons();
            _grid.DataBindingComplete += (s, e) =>
            {
                if (_grid.Columns.Contains("Id"))
                {
                    _grid.Columns["Id"].Visible = false;
                    _grid.Columns["Id"].Width = 1;
                }
            };

            var bottom = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(8, 8, 8, 10),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                MinimumSize = new Size(1000, 48)
            };
            _btnAssign = DialogButtons.MakeBarButton("Переставлена другому сотруднику");
            _btnWarehouse = DialogButtons.MakeBarButton("На склад");
            _btnWriteOff = DialogButtons.MakeBarButton("Списана");
            var btnAdd = DialogButtons.MakeBarButton("Добавить технику");
            var btnRefresh = DialogButtons.MakeBarButton("Обновить");
            var btnClose = DialogButtons.MakeBarButton("Закрыть");
            btnAdd.Click += OnAddEquipment;
            btnClose.DialogResult = DialogResult.Cancel;
            CancelButton = btnClose;

            _btnAssign.Click += OnAssign;
            _btnWarehouse.Click += OnWarehouse;
            _btnWriteOff.Click += OnWriteOff;
            btnRefresh.Click += (s, e) => Reload();
            bottom.Controls.Add(btnAdd);
            bottom.Controls.Add(_btnAssign);
            bottom.Controls.Add(_btnWarehouse);
            bottom.Controls.Add(_btnWriteOff);
            bottom.Controls.Add(btnRefresh);
            bottom.Controls.Add(btnClose);

            Controls.Add(_grid);
            Controls.Add(bottom);
            Controls.Add(_lblCount);

            DialogButtons.AttachAutoSizeOnShown(this);
            Reload();
        }

        private static void ApplyGridLayout(DataGridView grid)
        {
            grid.EnableHeadersVisualStyles = true;
            grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            var headerH = grid.Font.Height + 16;
            if (headerH < 32) headerH = 32;
            grid.ColumnHeadersHeight = headerH;
            var rowH = grid.Font.Height + 10;
            if (rowH < 26) rowH = 26;
            grid.RowTemplate.MinimumHeight = rowH;
            grid.RowTemplate.Height = rowH;
        }

        private void Reload()
        {
            try
            {
                _grid.DataSource = EquipmentAdminService.LoadDispositionQueue(_databasePath);
                var n = _grid.Rows.Count;
                _lblCount.Text = n == 0
                    ? "Список пуст — нет техники вне состава и на складе."
                    : "В списке: " + n + " ед. Выберите строку или добавьте новую технику.";
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            UpdateButtons();
        }

        private void UpdateButtons()
        {
            var has = TryGetSelectedEquipmentId(out _);
            _btnAssign.Enabled = has;
            _btnWarehouse.Enabled = has;
            _btnWriteOff.Enabled = has;
        }

        private bool TryGetSelectedEquipmentId(out int equipmentId)
        {
            equipmentId = 0;
            if (_grid.CurrentRow == null || _grid.CurrentRow.IsNewRow) return false;
            if (!_grid.Columns.Contains("Id")) return false;
            var v = _grid.CurrentRow.Cells["Id"].Value;
            if (v == null || v == DBNull.Value) return false;
            equipmentId = Convert.ToInt32(v);
            return true;
        }

        private string SelectedInv()
        {
            if (_grid.CurrentRow == null) return "";
            return _grid.CurrentRow.Cells["Инв. №"].Value as string ?? "";
        }

        private bool BlockWrite() =>
            ReadOnlyDatabaseGuard.BlockIfReadOnly(this, new AdminConfig { ReadOnlyDatabaseSnapshot = _readOnlyDb });

        private void OnAddEquipment(object sender, EventArgs e)
        {
            if (BlockWrite()) return;
            using (var dlg = new AddOutOfArmEquipmentForm(_databasePath))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    EquipmentAdminService.AddOutOfArmEquipment(_databasePath, dlg.InventoryNumber, dlg.EquipmentType,
                        dlg.Characteristics, dlg.Comment);
                    Reload();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void OnAssign(object sender, EventArgs e)
        {
            if (BlockWrite()) return;
            if (!TryGetSelectedEquipmentId(out var id)) return;
            using (var pick = new PersonSelectForm(_databasePath, "Перестановка",
                       "Новый сотрудник (техника станет «На АРМ»):"))
            {
                if (pick.ShowDialog(this) != DialogResult.OK || !pick.SelectedPersonId.HasValue) return;
                var inv = SelectedInv();
                var dr = MessageBox.Show(
                    "Переставить инв. № " + inv + " сотруднику:\n" + pick.SelectedFio + "?",
                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (dr != DialogResult.Yes) return;
                try
                {
                    EquipmentAdminService.AssignToPerson(_databasePath, id, pick.SelectedPersonId.Value);
                    Reload();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void OnWarehouse(object sender, EventArgs e)
        {
            if (BlockWrite()) return;
            if (!TryGetSelectedEquipmentId(out var id)) return;
            using (var wh = new WarehouseSelectForm(_databasePath))
            {
                if (wh.ShowDialog(this) != DialogResult.OK) return;
                if (string.IsNullOrWhiteSpace(wh.WarehouseName))
                {
                    MessageBox.Show("Укажите склад.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                var inv = SelectedInv();
                var dr = MessageBox.Show(
                    "Отправить инв. № " + inv + " на склад «" + wh.WarehouseName + "»?",
                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (dr != DialogResult.Yes) return;
                try
                {
                    EquipmentAdminService.MoveToWarehouse(_databasePath, id, wh.WarehouseName);
                    Reload();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void OnWriteOff(object sender, EventArgs e)
        {
            if (BlockWrite()) return;
            if (!TryGetSelectedEquipmentId(out var id)) return;
            string comment = null;
            using (var prompt = new TextPromptForm("Списание", "Комментарий (необязательно):", ""))
            {
                if (prompt.ShowDialog(this) != DialogResult.OK) return;
                comment = prompt.Value;
            }

            var inv = SelectedInv();
            var dr = MessageBox.Show(
                "Списать инв. № " + inv + "?" +
                (string.IsNullOrWhiteSpace(comment) ? "" : "\nКомментарий: " + comment),
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (dr != DialogResult.Yes) return;
            try
            {
                EquipmentAdminService.WriteOff(_databasePath, id, comment);
                Reload();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}