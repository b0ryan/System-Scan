using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using ComputerScan.Admin.Models;
using ComputerScan.Admin.Services;

namespace ComputerScan.Admin.Forms
{
    public sealed class EquipmentRepairForm : Form
    {
        private readonly string _databasePath;
        private readonly bool _readOnlyDb;
        private readonly ComboBox _cmbInv;
        private bool _invComboUpdating;
        private Timer _invSearchDebounce;
        private readonly Label _lblFound;
        private readonly DataGridView _grid;
        private readonly DataGridView _historyGrid;
        private readonly TabControl _tabs;
        private readonly Button _btnSend;
        private readonly Button _btnReturn;
        private readonly Button _btnRefresh;
        private readonly TextBox _txtDefect;
        private EquipmentRepairService.EquipmentLookupRow _found;

        public EquipmentRepairForm(string databasePath, bool readOnlyDatabase = false)
        {
            _databasePath = databasePath;
            _readOnlyDb = readOnlyDatabase;

            Text = "Отправка в ремонт";
            MinimumSize = new Size(960, 520);
            ClientSize = new Size(1040, 640);
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9f);
            Padding = new Padding(10);

            _tabs = new TabControl { Dock = DockStyle.Fill };

            var tabActive = new TabPage("В ремонте") { Padding = new Padding(6) };
            var activeRoot = new Panel { Dock = DockStyle.Fill };

            var searchRow = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 4,
                Padding = new Padding(0, 0, 0, 10)
            };
            searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            searchRow.Controls.Add(new Label
            {
                Text = "Инв. №:",
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 6, 8, 0)
            }, 0, 0);
            _cmbInv = new ComboBox
            {
                Anchor = AnchorStyles.Left | AnchorStyles.Right,
                Margin = new Padding(0, 3, 8, 0),
                DropDownStyle = ComboBoxStyle.DropDown,
                IntegralHeight = false,
                MaxDropDownItems = 16,
                Cursor = Cursors.IBeam
            };
            _invSearchDebounce = new Timer { Interval = 200 };
            _invSearchDebounce.Tick += (s, e) =>
            {
                _invSearchDebounce.Stop();
                RestoreMouseCursor();
                RefreshInventorySuggestions(openDropDown: true);
                RestoreMouseCursor();
            };
            _cmbInv.TextChanged += (s, e) =>
            {
                if (_invComboUpdating) return;
                RestoreMouseCursor();
                _found = null;
                UpdateButtons();
                _invSearchDebounce.Stop();
                _invSearchDebounce.Start();
            };
            _cmbInv.DropDown += (s, e) =>
            {
                RestoreMouseCursor();
                if (!_invComboUpdating)
                    RefreshInventorySuggestions(openDropDown: false);
                RestoreMouseCursor();
            };
            _cmbInv.MouseEnter += (s, e) => RestoreMouseCursor();
            _cmbInv.MouseMove += (s, e) => RestoreMouseCursor();
            _cmbInv.SelectionChangeCommitted += (s, e) =>
            {
                if (_invComboUpdating) return;
                if (_cmbInv.SelectedItem is InvSearchItem picked)
                    ApplyFound(picked.Row);
            };
            _cmbInv.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    FindEquipment();
                }
            };
            var btnFind = DialogButtons.MakeBarButton("Найти");
            btnFind.Click += (s, e) => FindEquipment();
            _btnSend = DialogButtons.MakeBarButton("Отправить в ремонт");
            _btnSend.Click += (s, e) => SendToRepair();
            searchRow.Controls.Add(_cmbInv, 1, 0);
            searchRow.Controls.Add(btnFind, 2, 0);
            searchRow.Controls.Add(_btnSend, 3, 0);

            _lblFound = new Label
            {
                Dock = DockStyle.Top,
                AutoSize = false,
                Height = 44,
                Padding = new Padding(4, 0, 4, 6),
                Text = "Введите инв. № и нажмите «Найти», либо откройте список стрелкой у поля и выберите строку."
            };

            var defectRow = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 2,
                Padding = new Padding(0, 0, 0, 8)
            };
            defectRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            defectRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            defectRow.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
            defectRow.Controls.Add(new Label
            {
                Text = "Неисправность:",
                AutoSize = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Left,
                Margin = new Padding(0, 6, 10, 0)
            }, 0, 0);
            _txtDefect = new TextBox
            {
                Multiline = true,
                Height = 64,
                ScrollBars = ScrollBars.Vertical,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top,
                Margin = new Padding(0, 3, 0, 0)
            };
            defectRow.Controls.Add(_txtDefect, 1, 0);

            var gridHost = new GroupBox
            {
                Text = "Техника в ремонте",
                Dock = DockStyle.Fill,
                Padding = new Padding(8)
            };
            _grid = CreateReadOnlyGrid();
            _grid.SelectionChanged += (s, e) => UpdateReturnButton();
            _grid.DataBindingComplete += (s, e) =>
            {
                if (_grid.Columns.Contains("Id"))
                {
                    _grid.Columns["Id"].Visible = false;
                    _grid.Columns["Id"].Width = 1;
                }

                if (_grid.Columns.Contains("Неисправность"))
                    _grid.Columns["Неисправность"].FillWeight = 160;
            };
            gridHost.Controls.Add(_grid);

            activeRoot.Controls.Add(gridHost);
            activeRoot.Controls.Add(defectRow);
            activeRoot.Controls.Add(_lblFound);
            activeRoot.Controls.Add(searchRow);
            tabActive.Controls.Add(activeRoot);

            var tabHistory = new TabPage("История ремонтов") { Padding = new Padding(6) };
            _historyGrid = CreateReadOnlyGrid();
            _historyGrid.DataBindingComplete += (s, e) =>
            {
                if (_historyGrid.Columns.Contains("Неисправность"))
                    _historyGrid.Columns["Неисправность"].FillWeight = 180;
                if (_historyGrid.Columns.Contains("Примечание"))
                    _historyGrid.Columns["Примечание"].FillWeight = 140;
            };
            tabHistory.Controls.Add(_historyGrid);

            _tabs.TabPages.Add(tabActive);
            _tabs.TabPages.Add(tabHistory);
            _tabs.SelectedIndexChanged += (s, e) =>
            {
                if (_tabs.SelectedIndex == 1)
                    ReloadHistoryGrid();
                UpdateTabButtons();
            };

            var bottom = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Padding = new Padding(0, 8, 0, 0)
            };
            _btnReturn = DialogButtons.MakeBarButton("Вернулась из ремонта");
            _btnReturn.Click += (s, e) => ReturnFromRepair();
            _btnRefresh = DialogButtons.MakeBarButton("Обновить");
            _btnRefresh.Click += (s, e) => ReloadCurrentTab();
            var btnClose = DialogButtons.MakeBarButton("Закрыть");
            btnClose.DialogResult = DialogResult.Cancel;
            bottom.Controls.Add(_btnReturn);
            bottom.Controls.Add(_btnRefresh);
            bottom.Controls.Add(btnClose);

            Controls.Add(_tabs);
            Controls.Add(bottom);
            CancelButton = btnClose;

            MouseMove += (s, e) => RestoreMouseCursor();
            MouseEnter += (s, e) => RestoreMouseCursor();
            DialogButtons.AttachAutoSizeOnShown(this);
            FormClosed += (s, e) => _invSearchDebounce?.Dispose();
            UpdateButtons();
            ReloadGrid();
            UpdateTabButtons();
        }

        private static DataGridView CreateReadOnlyGrid()
        {
            var grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BorderStyle = BorderStyle.Fixed3D
            };
            DataGridViewLayoutHelper.ApplyStandardHeaders(grid);
            return grid;
        }

        private bool BlockWrite() =>
            ReadOnlyDatabaseGuard.BlockIfReadOnly(this, new AdminConfig { ReadOnlyDatabaseSnapshot = _readOnlyDb });

        private void ReloadCurrentTab()
        {
            if (_tabs.SelectedIndex == 1)
                ReloadHistoryGrid();
            else
                ReloadGrid();
        }

        private void UpdateTabButtons()
        {
            _btnReturn.Visible = _tabs.SelectedIndex == 0;
            UpdateReturnButton();
        }

        private void RefreshInventorySuggestions(bool openDropDown)
        {
            if (_invComboUpdating) return;

            var text = _cmbInv.Text ?? "";
            var selectionStart = _cmbInv.SelectionStart;

            if (text.Trim().Length == 0)
            {
                _invComboUpdating = true;
                try
                {
                    _cmbInv.BeginUpdate();
                    if (_cmbInv.Items.Count > 0)
                        _cmbInv.Items.Clear();
                    _cmbInv.SelectedIndex = -1;
                    _cmbInv.EndUpdate();
                    if (_cmbInv.DroppedDown)
                        _cmbInv.DroppedDown = false;
                }
                finally
                {
                    _invComboUpdating = false;
                }

                return;
            }

            List<EquipmentRepairService.EquipmentLookupRow> matches;
            try
            {
                matches = EquipmentRepairService.SearchByInventoryPrefix(_databasePath, text.Trim(), 30);
            }
            catch
            {
                return;
            }

            var listChanged = _cmbInv.Items.Count != matches.Count;
            if (!listChanged)
            {
                for (var i = 0; i < matches.Count; i++)
                {
                    if (!(_cmbInv.Items[i] is InvSearchItem item) || item.Row.Id != matches[i].Id)
                    {
                        listChanged = true;
                        break;
                    }
                }
            }

            _invComboUpdating = true;
            try
            {
                if (listChanged)
                {
                    _cmbInv.BeginUpdate();
                    _cmbInv.Items.Clear();
                    foreach (var row in matches)
                        _cmbInv.Items.Add(new InvSearchItem(row));
                    _cmbInv.SelectedIndex = -1;
                    _cmbInv.EndUpdate();

                    // Обновление Items не должно заменять набранный текст или переводить курсор в начало.
                    if (!string.Equals(_cmbInv.Text, text, StringComparison.Ordinal))
                        _cmbInv.Text = text;
                }

                _cmbInv.SelectedIndex = -1;
                if (!string.Equals(_cmbInv.Text, text, StringComparison.Ordinal))
                    _cmbInv.Text = text;

                _cmbInv.SelectionStart = Math.Min(Math.Max(selectionStart, 0), text.Length);
                _cmbInv.SelectionLength = 0;

                if (openDropDown && _cmbInv.Items.Count > 0)
                {
                    if (!_cmbInv.DroppedDown)
                        _cmbInv.DroppedDown = true;

                    _cmbInv.SelectedIndex = -1;
                    if (!string.Equals(_cmbInv.Text, text, StringComparison.Ordinal))
                        _cmbInv.Text = text;
                    _cmbInv.SelectionStart = Math.Min(Math.Max(selectionStart, 0), text.Length);
                    _cmbInv.SelectionLength = 0;
                }
            }
            finally
            {
                _invComboUpdating = false;
            }
        }

        private void ApplyFound(EquipmentRepairService.EquipmentLookupRow row)
        {
            _found = row;
            if (row == null)
            {
                UpdateButtons();
                return;
            }

            _lblFound.Text = "Найдено: " + row.InventoryNumber + " — " + row.EquipmentType +
                             " | " + EquipmentStatusLabels.ToRussian(row.Status) +
                             " | " + row.LocationSummary;
            UpdateButtons();
        }

        private void FindEquipment()
        {
            if (_cmbInv.SelectedItem is InvSearchItem selected)
            {
                ApplyFound(selected.Row);
                return;
            }

            _found = null;
            List<EquipmentRepairService.EquipmentLookupRow> matches;
            try
            {
                matches = EquipmentRepairService.SearchByInventoryPrefix(_databasePath, _cmbInv.Text, 50);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (matches.Count == 1)
            {
                _invComboUpdating = true;
                try
                {
                    _cmbInv.SelectedItem = null;
                    _cmbInv.Text = matches[0].InventoryNumber;
                }
                finally
                {
                    _invComboUpdating = false;
                }

                ApplyFound(matches[0]);
                return;
            }

            if (matches.Count > 1)
            {
                _invComboUpdating = true;
                try
                {
                    _cmbInv.BeginUpdate();
                    _cmbInv.Items.Clear();
                    foreach (var row in matches)
                        _cmbInv.Items.Add(new InvSearchItem(row));
                    _cmbInv.EndUpdate();
                    _cmbInv.DroppedDown = true;
                }
                finally
                {
                    _invComboUpdating = false;
                }

                _lblFound.Text = "Найдено несколько единиц техники — выберите в списке (инв. № — тип).";
                UpdateButtons();
                return;
            }

            try
            {
                _found = EquipmentRepairService.FindByInventoryNumber(_databasePath, _cmbInv.Text);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            if (_found == null)
            {
                _lblFound.Text = "Техника с таким инв. № не найдена.";
                UpdateButtons();
                return;
            }

            ApplyFound(_found);
        }

        private sealed class InvSearchItem
        {
            public InvSearchItem(EquipmentRepairService.EquipmentLookupRow row) => Row = row;
            public EquipmentRepairService.EquipmentLookupRow Row { get; }
            public override string ToString() => Row.InventoryNumber + " — " + Row.EquipmentType;
        }

        private void SendToRepair()
        {
            if (BlockWrite()) return;
            if (_found == null)
            {
                MessageBox.Show("Сначала найдите технику по инв. №.", Text, MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            if (_found.Status == EquipmentStatuses.InRepair)
            {
                MessageBox.Show("Техника уже в ремонте.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (_found.Status == EquipmentStatuses.WrittenOff)
            {
                MessageBox.Show("Списанную технику нельзя отправить в ремонт.", Text, MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            var defect = (_txtDefect.Text ?? "").Trim();
            if (defect.Length == 0)
            {
                MessageBox.Show("Укажите неисправность в поле «Неисправность».", Text, MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                _txtDefect.Focus();
                return;
            }

            if (MessageBox.Show(
                    "Отправить в ремонт «" + _found.InventoryNumber + "» (" + _found.EquipmentType + ")?\n" +
                    "В списках адрес станет «" + EquipmentRepairService.RepairLocationLabel + "».",
                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            try
            {
                EquipmentRepairService.SendToRepair(_databasePath, _found.Id, defect);
                _found = null;
                _txtDefect.Clear();
                _lblFound.Text = "Техника отправлена в ремонт.";
                ReloadGrid();
                if (_tabs.SelectedIndex == 1)
                    ReloadHistoryGrid();
                UpdateButtons();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ReturnFromRepair()
        {
            if (BlockWrite()) return;
            var id = SelectedRepairId();
            if (!id.HasValue) return;
            var inv = _grid.CurrentRow?.Cells["Инв. №"]?.Value as string ?? "";
            if (MessageBox.Show(
                    "Вернуть из ремонта «" + inv + "»?\nАдрес и место будут восстановлены как до отправки.",
                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            try
            {
                EquipmentRepairService.ReturnFromRepair(_databasePath, id.Value);
                ReloadGrid();
                ReloadHistoryGrid();
                _found = null;
                _lblFound.Text = "Техника возвращена из ремонта.";
                UpdateButtons();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private int? SelectedRepairId()
        {
            if (_grid.CurrentRow == null || _grid.CurrentRow.IsNewRow) return null;
            if (!_grid.Columns.Contains("Id")) return null;
            var v = _grid.CurrentRow.Cells["Id"].Value;
            if (v == null || v == DBNull.Value) return null;
            return Convert.ToInt32(v);
        }

        private void ReloadGrid()
        {
            try
            {
                _grid.DataSource = EquipmentRepairService.LoadInRepair(_databasePath);
                if (_grid.Rows.Count > 0)
                {
                    _grid.ClearSelection();
                    _grid.Rows[0].Selected = true;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            UpdateReturnButton();
        }

        private void ReloadHistoryGrid()
        {
            try
            {
                _historyGrid.DataSource = EquipmentRepairService.LoadRepairHistory(_databasePath);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void UpdateButtons()
        {
            var canSend = _found != null &&
                          _found.Status != EquipmentStatuses.InRepair &&
                          _found.Status != EquipmentStatuses.WrittenOff;
            _btnSend.Enabled = canSend && !_readOnlyDb;
            UpdateReturnButton();
        }

        private void UpdateReturnButton()
        {
            _btnReturn.Enabled = _tabs.SelectedIndex == 0 && !_readOnlyDb && SelectedRepairId().HasValue;
        }

        private void RestoreMouseCursor()
        {
            try
            {
                Cursor.Show();
                Cursor.Current = Cursors.Arrow;
                if (!IsDisposed)
                    Cursor = Cursors.Arrow;
            }
            catch
            {
            }
        }
    }
}