using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using ComputerScan.Admin.Data;
using ComputerScan.Admin.Services;

namespace ComputerScan.Admin.Forms
{
    public sealed class MainForm : Form
    {
        private readonly string _appDir;
        private AdminConfig _config;
        private readonly DataGridView _grid;
        private readonly DataGridView _equipmentGrid;
        private readonly Button _btnEquipReassign;
        private readonly Button _btnEquipWarehouse;
        private readonly Button _btnEquipWriteOff;
        private readonly Button _btnEquipEditModel;
        private readonly DataGridView _snapshotGrid;
        private readonly DataGridView _changeLogGrid;
        private readonly TabControl _detailTabs;
        private readonly ToolStripStatusLabel _status;
        private readonly TextBox _txtSearch;
        private readonly FlowLayoutPanel _toolbar;
        private readonly FlowLayoutPanel _equipToolbar;
        private int? _selectedPersonId;

        public MainForm(string appDir, AdminConfig config)
        {
            _appDir = appDir;
            _config = config;

            Text = "ComputerScan — администрирование";
            MinimumSize = new Size(960, 600);
            ClientSize = new Size(1050, 700);
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Font;
            AutoScaleDimensions = new SizeF(96F, 96F);
            Font = new Font("Segoe UI", 9f);

            _toolbar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(8, 10, 8, 8),
                WrapContents = true,
                MinimumSize = new Size(0, 40)
            };

            _toolbar.Controls.Add(MakeButton("Импорт", OnImport));
            _toolbar.Controls.Add(MakeButton("Справочник", OnReference));
            _toolbar.Controls.Add(MakeButton("Собрать комплект сотрудника", OnKit));
            _toolbar.Controls.Add(MakeButton("Техника вне состава", OnDisposition));
            _toolbar.Controls.Add(MakeButton("Неполноценные АРМ", OnIncompleteArm));
            _toolbar.Controls.Add(MakeButton("Отчёты", OnReportsStub));
            _toolbar.Controls.Add(MakeButton("Настройки", OnSettings));

            var searchBar = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 3,
                RowCount = 1,
                Padding = new Padding(8, 6, 8, 6)
            };
            searchBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            searchBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            searchBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            searchBar.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var lbl = new Label
            {
                Text = "Поиск (ФИО / инв. №):",
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 6, 10, 0)
            };
            _txtSearch = new TextBox
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 3, 8, 0),
                MinimumSize = new Size(80, 0)
            };
            var btnSearch = new Button
            {
                Text = "Найти",
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 2, 0, 0)
            };
            btnSearch.Click += (s, e) => ReloadGrid(_txtSearch.Text.Trim());
            _txtSearch.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) ReloadGrid(_txtSearch.Text.Trim());
            };
            searchBar.Controls.Add(lbl, 0, 0);
            searchBar.Controls.Add(_txtSearch, 1, 0);
            searchBar.Controls.Add(btnSearch, 2, 0);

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
                BorderStyle = BorderStyle.None
            };
            ApplyGridLayout(_grid);
            _grid.SelectionChanged += OnPersonSelectionChanged;
            _grid.DataBindingComplete += OnPersonGridBound;

            _equipmentGrid = CreateReadOnlyGrid();
            _equipmentGrid.SelectionChanged += (s, e) => UpdateEquipmentButtons();
            _equipmentGrid.DataBindingComplete += OnEquipmentGridBound;
            _snapshotGrid = CreateReadOnlyGrid();
            _snapshotGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            _snapshotGrid.DataBindingComplete += OnSnapshotGridBound;

            _changeLogGrid = CreateReadOnlyGrid();

            _detailTabs = new TabControl { Dock = DockStyle.Fill };
            _detailTabs.TabPages.Add(new TabPage("Техника") { Padding = new Padding(4, 4, 4, 4) });
            _detailTabs.TabPages.Add(new TabPage("Снимок ПК") { Padding = new Padding(4) });
            _detailTabs.TabPages.Add(new TabPage("Журнал изменений") { Padding = new Padding(4) });
            _snapshotGrid.Dock = DockStyle.Fill;
            _changeLogGrid.Dock = DockStyle.Fill;

            _equipToolbar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(4, 4, 4, 6),
                WrapContents = true
            };
            _btnEquipReassign = MakeEquipBarButton("Переставить сотруднику…");
            _btnEquipWarehouse = MakeEquipBarButton("На склад…");
            _btnEquipWriteOff = MakeEquipBarButton("Списать…");
            _btnEquipEditModel = MakeEquipBarButton("Изменить модель…");
            _btnEquipReassign.Click += OnEquipReassign;
            _btnEquipWarehouse.Click += OnEquipWarehouse;
            _btnEquipWriteOff.Click += OnEquipWriteOff;
            _btnEquipEditModel.Click += OnEquipEditModel;
            _equipToolbar.Controls.Add(_btnEquipReassign);
            _equipToolbar.Controls.Add(_btnEquipWarehouse);
            _equipToolbar.Controls.Add(_btnEquipWriteOff);
            _equipToolbar.Controls.Add(_btnEquipEditModel);

            var equipGridHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 6, 0, 0) };
            _equipmentGrid.Dock = DockStyle.Fill;
            equipGridHost.Controls.Add(_equipmentGrid);
            _detailTabs.TabPages[0].Controls.Add(equipGridHost);
            _detailTabs.TabPages[0].Controls.Add(_equipToolbar);
            _detailTabs.TabPages[1].Controls.Add(_snapshotGrid);
            _detailTabs.TabPages[2].Controls.Add(_changeLogGrid);

            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                SplitterWidth = 6,
                Panel1MinSize = 80,
                Panel2MinSize = 120
            };
            split.Panel1.Controls.Add(_grid);
            split.Panel2.Controls.Add(_detailTabs);
            Load += (s, e) =>
            {
                split.SplitterDistance = Math.Max(180, (int)(ClientSize.Height * 0.40));
                RefreshToolbarLayout();
            };
            Shown += (s, e) => RefreshToolbarLayout();

            var strip = new StatusStrip();
            _status = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
            strip.Items.Add(_status);

            Controls.Add(split);
            Controls.Add(searchBar);
            Controls.Add(_toolbar);
            Controls.Add(strip);

            ReloadGrid(null);
            UpdateStatus();
        }

        private void RefreshToolbarLayout()
        {
            DialogButtons.RefreshAutoSizedButtons(_toolbar);
            DialogButtons.RefreshAutoSizedButtons(_equipToolbar);
            _toolbar.PerformLayout();
            _equipToolbar.PerformLayout();
        }

        private static Button MakeButton(string text, EventHandler click)
        {
            var b = DialogButtons.MakeBarButton(text);
            b.Click += click;
            return b;
        }

        private DataGridView CreateReadOnlyGrid()
        {
            var grid = new DataGridView
            {
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                RowHeadersVisible = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                BorderStyle = BorderStyle.None
            };
            ApplyGridLayout(grid);
            return grid;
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

        private void UpdateStatus()
        {
            var refDir = string.IsNullOrWhiteSpace(_config.ReferenceExportFolder)
                ? _appDir
                : _config.ReferenceExportFolder;
            var dbLabel = DatabaseExclusiveSession.PathForSettings(_config.DatabasePath);
            _status.Text = "БД: " + (dbLabel ?? "") + "    Экспорт справочника: " + refDir;
        }

        private void OnPersonGridBound(object sender, DataGridViewBindingCompleteEventArgs e)
        {
            if (_grid.Columns.Contains("Id"))
            {
                _grid.Columns["Id"].Visible = false;
                _grid.Columns["Id"].Width = 1;
            }
        }

        private void OnEquipmentGridBound(object sender, DataGridViewBindingCompleteEventArgs e)
        {
            if (_equipmentGrid.Columns.Contains("Id"))
            {
                _equipmentGrid.Columns["Id"].Visible = false;
                _equipmentGrid.Columns["Id"].Width = 1;
            }

            if (_equipmentGrid.Columns.Contains("Статус"))
                _equipmentGrid.Columns["Статус"].Visible = false;
            UpdateEquipmentButtons();
        }

        private void UpdateEquipmentButtons()
        {
            var ok = TryGetSelectedOnArmEquipmentId(out _);
            if (_btnEquipReassign != null) _btnEquipReassign.Enabled = ok;
            if (_btnEquipWarehouse != null) _btnEquipWarehouse.Enabled = ok;
            if (_btnEquipWriteOff != null) _btnEquipWriteOff.Enabled = ok;
            if (_btnEquipEditModel != null) _btnEquipEditModel.Enabled = ok;
        }

        private static Button MakeEquipBarButton(string text) => DialogButtons.MakeBarButton(text);

        private bool TryGetSelectedOnArmEquipmentId(out int equipmentId)
        {
            equipmentId = 0;
            if (_equipmentGrid.CurrentRow == null || _equipmentGrid.CurrentRow.IsNewRow) return false;
            if (!_equipmentGrid.Columns.Contains("Id")) return false;
            var v = _equipmentGrid.CurrentRow.Cells["Id"].Value;
            if (v == null || v == DBNull.Value) return false;
            equipmentId = Convert.ToInt32(v);
            return true;
        }

        private void OnEquipReassign(object sender, EventArgs e)
        {
            if (!_selectedPersonId.HasValue || !TryGetSelectedOnArmEquipmentId(out var equipId)) return;
            var inv = _equipmentGrid.CurrentRow.Cells["Инв. №"].Value as string ?? "";
            using (var pick = new PersonSelectForm(_config.DatabasePath, "Перестановка техники",
                       "Новый сотрудник:"))
            {
                if (pick.ShowDialog(this) != DialogResult.OK || !pick.SelectedPersonId.HasValue) return;
                if (pick.SelectedPersonId.Value == _selectedPersonId.Value)
                {
                    MessageBox.Show("Выберите другого сотрудника.", Text, MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    return;
                }

                var armIssues = ArmCompletenessChecker.ValidateEquipmentMove(_config.DatabasePath, equipId,
                    _selectedPersonId.Value, pick.SelectedPersonId.Value);
                if (armIssues.Count > 0 &&
                    !IncompleteArmWarningForm.AskProceedDespiteWarning(this, armIssues))
                    return;

                var dr = MessageBox.Show(
                    "Переставить инв. № " + inv + " сотруднику:\n" + pick.SelectedFio + "?",
                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (dr != DialogResult.Yes) return;
                try
                {
                    EquipmentAdminService.AssignToPerson(_config.DatabasePath, equipId, pick.SelectedPersonId.Value);
                    OnPersonSelectionChanged(null, EventArgs.Empty);
                    ReloadGrid(_txtSearch.Text.Trim());
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void OnEquipWarehouse(object sender, EventArgs e)
        {
            if (!_selectedPersonId.HasValue || !TryGetSelectedOnArmEquipmentId(out var equipId)) return;
            var inv = _equipmentGrid.CurrentRow.Cells["Инв. №"].Value as string ?? "";
            var armIssues = ArmCompletenessChecker.ValidateRemovalFromPerson(_config.DatabasePath, equipId,
                _selectedPersonId.Value);
            if (armIssues.Count > 0 &&
                !IncompleteArmWarningForm.AskProceedDespiteWarning(this, armIssues))
                return;

            using (var wh = new WarehouseSelectForm(_config.DatabasePath))
            {
                if (wh.ShowDialog(this) != DialogResult.OK) return;
                if (string.IsNullOrWhiteSpace(wh.WarehouseName))
                {
                    MessageBox.Show("Укажите склад.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                var dr = MessageBox.Show(
                    "Отправить инв. № " + inv + " на склад «" + wh.WarehouseName + "»?",
                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (dr != DialogResult.Yes) return;
                try
                {
                    EquipmentAdminService.MoveToWarehouse(_config.DatabasePath, equipId, wh.WarehouseName);
                    OnPersonSelectionChanged(null, EventArgs.Empty);
                    ReloadGrid(_txtSearch.Text.Trim());
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void OnEquipWriteOff(object sender, EventArgs e)
        {
            if (!_selectedPersonId.HasValue || !TryGetSelectedOnArmEquipmentId(out var equipId)) return;
            var inv = _equipmentGrid.CurrentRow.Cells["Инв. №"].Value as string ?? "";
            var armIssues = ArmCompletenessChecker.ValidateRemovalFromPerson(_config.DatabasePath, equipId,
                _selectedPersonId.Value);
            if (armIssues.Count > 0 &&
                !IncompleteArmWarningForm.AskProceedDespiteWarning(this, armIssues))
                return;

            string comment = null;
            using (var prompt = new TextPromptForm("Списание", "Комментарий (необязательно):", ""))
            {
                if (prompt.ShowDialog(this) != DialogResult.OK) return;
                comment = prompt.Value;
            }

            var dr = MessageBox.Show(
                "Списать инв. № " + inv + "?" +
                (string.IsNullOrWhiteSpace(comment) ? "" : "\nКомментарий: " + comment),
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (dr != DialogResult.Yes) return;
            try
            {
                EquipmentAdminService.WriteOff(_config.DatabasePath, equipId, comment);
                OnPersonSelectionChanged(null, EventArgs.Empty);
                ReloadGrid(_txtSearch.Text.Trim());
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OnEquipEditModel(object sender, EventArgs e)
        {
            if (!TryGetSelectedOnArmEquipmentId(out var equipId)) return;
            var inv = _equipmentGrid.CurrentRow.Cells["Инв. №"].Value as string ?? "";
            var current = _equipmentGrid.CurrentRow.Cells["Модель"].Value as string ?? "";
            using (var prompt = new TextPromptForm("Модель техники", "Инв. № " + inv, current))
            {
                if (prompt.ShowDialog(this) != DialogResult.OK) return;
                var dr = MessageBox.Show(
                    "Сохранить новую модель для инв. № " + inv + "?",
                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (dr != DialogResult.Yes) return;
                try
                {
                    EquipmentAdminService.UpdateModel(_config.DatabasePath, equipId, prompt.Value);
                    OnPersonSelectionChanged(null, EventArgs.Empty);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void OnSnapshotGridBound(object sender, DataGridViewBindingCompleteEventArgs e)
        {
            if (_snapshotGrid.Columns.Contains("Поле"))
            {
                _snapshotGrid.Columns["Поле"].Width = 220;
                _snapshotGrid.Columns["Поле"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            }
            if (_snapshotGrid.Columns.Contains("Значение"))
                _snapshotGrid.Columns["Значение"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        }

        private void OnPersonSelectionChanged(object sender, EventArgs e)
        {
            _selectedPersonId = null;
            if (_grid.CurrentRow == null || _grid.CurrentRow.IsNewRow)
            {
                ClearDetailPanel();
                return;
            }

            if (_grid.Columns.Contains("Id") && _grid.CurrentRow.Cells["Id"].Value != null &&
                _grid.CurrentRow.Cells["Id"].Value != DBNull.Value)
                _selectedPersonId = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            else
            {
                var fio = _grid.CurrentRow.Cells["ФИО"].Value as string;
                _selectedPersonId = PersonEquipmentQuery.FindPersonIdByFio(_config.DatabasePath, fio);
            }

            if (!_selectedPersonId.HasValue)
            {
                ClearDetailPanel();
                return;
            }

            var personId = _selectedPersonId.Value;
            try
            {
                _equipmentGrid.DataSource = PersonEquipmentQuery.LoadForPerson(_config.DatabasePath, personId);
                _snapshotGrid.DataSource = PersonDetailQuery.LoadSnapshotRows(_config.DatabasePath, personId);
                _changeLogGrid.DataSource = PersonDetailQuery.LoadChangeLog(_config.DatabasePath, personId);
                _detailTabs.TabPages[0].Text = "Техника (" + _equipmentGrid.Rows.Count + ")";
                _detailTabs.TabPages[2].Text = "Журнал изменений (" + _changeLogGrid.Rows.Count + ")";
            }
            catch (Exception ex)
            {
                ClearDetailPanel();
                MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ClearDetailPanel()
        {
            _equipmentGrid.DataSource = null;
            _snapshotGrid.DataSource = null;
            _changeLogGrid.DataSource = null;
            _detailTabs.TabPages[0].Text = "Техника";
            _detailTabs.TabPages[2].Text = "Журнал изменений";
        }

        private void ReloadGrid(string filter)
        {
            try
            {
                using (var conn = DatabaseInitializer.Open(_config.DatabasePath))
                using (var cmd = conn.CreateCommand())
                {
                    if (string.IsNullOrWhiteSpace(filter))
                    {
                        cmd.CommandText =
                            @"SELECT p.Id, p.Fio AS ""ФИО"", p.Kabinet AS ""Кабинет"", p.Address AS ""Адрес"",
                                     p.LastScanDate AS ""Дата сбора"",
                                     (SELECT COUNT(*) FROM Equipment e WHERE e.PersonId = p.Id AND e.Status = 'OnArm') AS ""Ед. техники""
                              FROM Person p
                              ORDER BY p.Fio";
                    }
                    else
                    {
                        cmd.CommandText =
                            @"SELECT DISTINCT p.Id, p.Fio AS ""ФИО"", p.Kabinet AS ""Кабинет"", p.Address AS ""Адрес"",
                                     p.LastScanDate AS ""Дата сбора"",
                                     (SELECT COUNT(*) FROM Equipment e2 WHERE e2.PersonId = p.Id AND e2.Status = 'OnArm') AS ""Ед. техники""
                              FROM Person p
                              LEFT JOIN Equipment eq ON eq.PersonId = p.Id
                              WHERE p.Fio LIKE @f OR eq.InventoryNumber LIKE @f
                              ORDER BY p.Fio";
                        cmd.Parameters.AddWithValue("@f", "%" + filter + "%");
                    }

                    var table = new DataTable();
                    using (var r = cmd.ExecuteReader())
                        table.Load(r);
                    _grid.DataSource = table;
                }

                if (_grid.Rows.Count > 0)
                    _grid.Rows[0].Selected = true;
                else
                    ClearDetailPanel();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OnImport(object sender, EventArgs e)
        {
            using (var dlg = new OpenFileDialog
            {
                Filter = "CSV|*.csv|Все|*.*",
                Title = "Выберите inventory.csv или резервный ФИО.csv"
            })
            {
                if (dlg.ShowDialog() != DialogResult.OK) return;

                var force = false;
                if (InventoryImportService.IsFileAlreadyImported(_config.DatabasePath, dlg.FileName))
                {
                    var dr = MessageBox.Show(
                        "Этот файл уже импортировался (тот же хэш). Повторить импорт?\nСтроки с тем же ФИО и датой сбора будут пропущены.",
                        Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                    if (dr != DialogResult.Yes) return;
                    force = true;
                }

                ImportResult importResult;
                try
                {
                    importResult = InventoryImportService.ImportFromFile(_config.DatabasePath, dlg.FileName, force);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Ошибка импорта:\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                if (importResult.Errors.Count > 0)
                {
                    MessageBox.Show(string.Join(Environment.NewLine, importResult.Errors), Text,
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    if (importResult.RowsApplied == 0) return;
                }

                var msg = "Всего строк: " + importResult.RowsTotal +
                          "\nПрименено: " + importResult.RowsApplied +
                          "\nПропущено: " + importResult.RowsSkipped;
                if (importResult.RenameSucceeded)
                    msg += "\n\nФайл переименован:\n" + importResult.JournalPath;
                else if (!string.IsNullOrEmpty(importResult.RenameError))
                    msg += "\n\n" + string.Join("\n", importResult.Warnings);

                if (importResult.Warnings.Count > 0 && importResult.RenameSucceeded)
                    msg += "\n\n" + string.Join("\n", importResult.Warnings);

                MessageBox.Show(msg, Text, MessageBoxButtons.OK,
                    importResult.RenameSucceeded ? MessageBoxIcon.Information : MessageBoxIcon.Warning);

                var armDlg = new List<string>();
                foreach (var w in importResult.Warnings)
                    if (w.IndexOf("неполн", StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                        w.IndexOf("АРМ", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        w.IndexOf("монитор", StringComparison.CurrentCultureIgnoreCase) >= 0)
                        armDlg.Add(w);
                if (armDlg.Count > 0)
                    IncompleteArmWarningForm.ShowWarning(this, armDlg);

                ReloadGrid(_txtSearch.Text.Trim());
            }
        }

        private void OnReference(object sender, EventArgs e)
        {
            try
            {
                using (var dlg = new ReferenceForm(
                           _config.DatabasePath,
                           string.IsNullOrWhiteSpace(_config.ReferenceExportFolder)
                               ? _appDir
                               : _config.ReferenceExportFolder,
                           _appDir))
                {
                    dlg.ShowDialog(this);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnKit(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_config.ClientExePath) || !System.IO.File.Exists(_config.ClientExePath))
            {
                MessageBox.Show("Укажите путь к ComputerScan.Client.exe в настройках.", Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using (var dlg = new ClientKitForm(_config, _appDir))
            {
                dlg.ShowDialog(this);
            }
        }

        private void OnIncompleteArm(object sender, EventArgs e)
        {
            try
            {
                using (var dlg = new IncompleteArmForm(_config.DatabasePath))
                {
                    dlg.ShowDialog(this);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OnDisposition(object sender, EventArgs e)
        {
            try
            {
                using (var dlg = new DispositionForm(_config.DatabasePath))
                {
                    dlg.ShowDialog(this);
                }

                ReloadGrid(_txtSearch.Text.Trim());
                if (_selectedPersonId.HasValue)
                    OnPersonSelectionChanged(null, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OnReportsStub(object sender, EventArgs e)
        {
            using (var dlg = new ReportsForm(_config.DatabasePath, _appDir))
            {
                dlg.ShowDialog(this);
            }
        }

        private void OnSettings(object sender, EventArgs e)
        {
            using (var dlg = new SettingsForm(_config, _appDir, firstRun: false))
            {
                if (dlg.ShowDialog() != DialogResult.OK) return;
                _config = AdminConfig.Load(_appDir);
                try
                {
                    DatabaseInitializer.EnsureCreated(_config.DatabasePath);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                ReloadGrid(_txtSearch.Text.Trim());
                UpdateStatus();
            }
        }
    }
}