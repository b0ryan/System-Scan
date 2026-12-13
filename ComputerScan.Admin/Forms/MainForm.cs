using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using ComputerScan.Admin.Data;
using ComputerScan.Admin.Services;

namespace ComputerScan.Admin.Forms
{
    public sealed class MainForm : Form
    {
        private enum MainListMode
        {
            Persons,
            Equipment
        }

        private readonly string _appDir;
        private AdminConfig _config;
        private readonly DataGridView _grid;
        private readonly DataGridView _equipmentGrid;
        private readonly Button _btnEquipReassign;
        private readonly Button _btnEquipWarehouse;
        private readonly Button _btnEquipWriteOff;
        private readonly Button _btnEquipEditModel;
        private readonly Button _btnEquipEditInv;
        private readonly DataGridView _snapshotGrid;
        private readonly DataGridView _changeLogGrid;
        private readonly TabControl _detailTabs;
        private readonly ToolStripStatusLabel _status;
        private readonly TextBox _txtSearch;
        private readonly TableLayoutPanel _toolbarHost;
        private readonly FlowLayoutPanel _toolbar;
        private readonly Button _btnHelp;
        private AdminHelpForm _helpForm;
        private readonly FlowLayoutPanel _equipToolbar;
        private readonly FlowLayoutPanel _personToolbar;
        private readonly CheckBox _chkShowArchived;
        private readonly CheckBox _chkSearchInChangeLog;
        private readonly Button _btnPersonCard;
        private readonly Button _btnArchivePerson;
        private readonly Button _btnRestorePerson;
        private readonly RadioButton _rbListPersons;
        private readonly RadioButton _rbListEquipment;
        private readonly DataGridView _unitInfoGrid;
        private readonly Button _btnEquipEditVipNet;
        private MainListMode _listMode = MainListMode.Persons;
        private readonly bool _readOnlyDb;
        private int? _selectedPersonId;
        private int? _selectedEquipmentId;

        public MainForm(string appDir, AdminConfig config)
        {
            _appDir = appDir;
            _config = config;
            _readOnlyDb = config.ReadOnlyDatabaseSnapshot;

            Text = _readOnlyDb
                ? "ComputerScan — приложение администратора — Работа с копией БД только чтение"
                : "ComputerScan — приложение администратора";
            MinimumSize = new Size(960, 600);
            ClientSize = new Size(1050, 700);
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Font;
            AutoScaleDimensions = new SizeF(96F, 96F);
            Font = new Font("Segoe UI", 9f);

            _toolbarHost = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(8, 10, 8, 8)
            };
            _toolbarHost.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            _toolbarHost.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _toolbarHost.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            _toolbar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                MinimumSize = new Size(0, 40)
            };

            _toolbar.Controls.Add(MakeButton("Импорт", OnImport));
            _toolbar.Controls.Add(MakeButton("Справочник", OnReference));
            _toolbar.Controls.Add(MakeMenuButton("Проверка",
                ("Проверки", OnIntegrityChecks),
                ("Техника вне состава", OnDisposition),
                ("Неполноценные АРМ", OnIncompleteArm)));
            _toolbar.Controls.Add(MakeMenuButton("Сервис",
                ("Собрать приложение сотрудника", OnKit),
                ("Заправка картриджей", OnCartridgeRefill),
                ("Отправка в ремонт", OnEquipmentRepair)));
            _toolbar.Controls.Add(MakeButton("Отчёты", OnReportsStub));
            _toolbar.Controls.Add(MakeButton("Настройки", OnSettings));

            _btnHelp = MakeButton("Справка", OnHelp);
            _btnHelp.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnHelp.Margin = new Padding(8, 0, 0, 6);
            _toolbarHost.Controls.Add(_toolbar, 0, 0);
            _toolbarHost.Controls.Add(_btnHelp, 1, 0);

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
                Text = "Поиск",
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                TextAlign = ContentAlignment.MiddleLeft,
                Margin = new Padding(0, 6, 10, 0)
            };
            _txtSearch = new TextBox
            {
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top,
                Margin = new Padding(0, 0, 8, 0),
                MinimumSize = new Size(80, 23)
            };
            TextBoxCueBanner.Set(_txtSearch, "поиск по ФИО инв. № или випнет");
            var btnSearch = DialogButtons.MakeBarButton("Найти");
            btnSearch.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            btnSearch.Margin = new Padding(0);
            btnSearch.Click += (s, e) => ReloadMainList(_txtSearch.Text.Trim());
            _txtSearch.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) ReloadMainList(_txtSearch.Text.Trim());
            };
            searchBar.Controls.Add(lbl, 0, 0);
            searchBar.Controls.Add(_txtSearch, 1, 0);
            searchBar.Controls.Add(btnSearch, 2, 0);

            _personToolbar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(8, 0, 8, 8),
                WrapContents = true
            };
            _chkShowArchived = new CheckBox
            {
                Text = "Показать архив",
                AutoSize = true,
                Margin = new Padding(0, 6, 20, 0)
            };
            _chkShowArchived.CheckedChanged += (s, e) => ReloadMainList(_txtSearch.Text.Trim());

            var listModeBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(8, 0, 8, 4),
                WrapContents = true
            };
            _rbListPersons = new RadioButton
            {
                Text = "Сотрудники",
                AutoSize = true,
                Checked = true,
                Margin = new Padding(0, 4, 24, 0)
            };
            _rbListEquipment = new RadioButton
            {
                Text = "Техника",
                AutoSize = true,
                Margin = new Padding(0, 4, 0, 0)
            };
            _rbListPersons.CheckedChanged += (s, e) =>
            {
                if (_rbListPersons.Checked) SetMainListMode(MainListMode.Persons);
            };
            _rbListEquipment.CheckedChanged += (s, e) =>
            {
                if (_rbListEquipment.Checked) SetMainListMode(MainListMode.Equipment);
            };
            listModeBar.Controls.Add(_rbListPersons);
            listModeBar.Controls.Add(_rbListEquipment);
            _chkSearchInChangeLog = new CheckBox
            {
                Text = "Искать по журналу изменений",
                AutoSize = true,
                Checked = false,
                Margin = new Padding(24, 4, 0, 0)
            };
            _chkSearchInChangeLog.CheckedChanged += (s, e) => ReloadMainList(_txtSearch.Text.Trim());
            listModeBar.Controls.Add(_chkSearchInChangeLog);
            _btnPersonCard = MakeButton("Карточка АРМ", OnPersonCard);
            _btnArchivePerson = MakeButton("В архив", OnArchivePerson);
            _btnRestorePerson = MakeButton("Восстановить из архива", OnRestorePerson);
            _personToolbar.Controls.Add(_chkShowArchived);
            _personToolbar.Controls.Add(_btnPersonCard);
            _personToolbar.Controls.Add(_btnArchivePerson);
            _personToolbar.Controls.Add(_btnRestorePerson);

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
            _grid.SelectionChanged += OnMainListSelectionChanged;
            _grid.DataBindingComplete += OnMainListGridBound;

            _unitInfoGrid = CreateReadOnlyGrid();
            _unitInfoGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            _unitInfoGrid.DataBindingComplete += (s, e) =>
            {
                if (_unitInfoGrid.Columns.Contains("Поле"))
                {
                    _unitInfoGrid.Columns["Поле"].Width = 220;
                    _unitInfoGrid.Columns["Поле"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                }

                if (_unitInfoGrid.Columns.Contains("Значение"))
                    _unitInfoGrid.Columns["Значение"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            };

            _equipmentGrid = CreateReadOnlyGrid();
            _equipmentGrid.SelectionChanged += (s, e) => UpdateEquipmentButtons();
            _equipmentGrid.DataBindingComplete += OnEquipmentGridBound;
            _snapshotGrid = CreateReadOnlyGrid();
            _snapshotGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            _snapshotGrid.DataBindingComplete += OnSnapshotGridBound;

            _changeLogGrid = CreateReadOnlyGrid();
            ConfigureChangeLogGrid(_changeLogGrid);
            _changeLogGrid.DataBindingComplete += OnChangeLogGridBound;
            _changeLogGrid.ColumnWidthChanged += OnChangeLogColumnWidthChanged;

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
            _btnEquipReassign = MakeEquipBarButton("Переставить сотруднику");
            _btnEquipWarehouse = MakeEquipBarButton("На склад");
            _btnEquipWriteOff = MakeEquipBarButton("Списать");
            _btnEquipEditModel = MakeEquipBarButton("Изменить модель");
            _btnEquipEditInv = MakeEquipBarButton("Изменить инв. №");
            _btnEquipEditVipNet = MakeEquipBarButton("ViPNet");
            _btnEquipReassign.Click += OnEquipReassign;
            _btnEquipWarehouse.Click += OnEquipWarehouse;
            _btnEquipWriteOff.Click += OnEquipWriteOff;
            _btnEquipEditModel.Click += OnEquipEditModel;
            _btnEquipEditInv.Click += OnEquipEditInv;
            _btnEquipEditVipNet.Click += OnEquipEditVipNet;
            _equipToolbar.Controls.Add(_btnEquipReassign);
            _equipToolbar.Controls.Add(_btnEquipWarehouse);
            _equipToolbar.Controls.Add(_btnEquipWriteOff);
            _equipToolbar.Controls.Add(_btnEquipEditInv);
            _equipToolbar.Controls.Add(_btnEquipEditModel);
            _equipToolbar.Controls.Add(_btnEquipEditVipNet);

            var equipGridHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 6, 0, 0) };
            _equipmentGrid.Dock = DockStyle.Fill;
            _unitInfoGrid.Dock = DockStyle.Fill;
            equipGridHost.Controls.Add(_equipmentGrid);
            equipGridHost.Controls.Add(_unitInfoGrid);
            _unitInfoGrid.Visible = false;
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
            var mainListHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8, 0, 8, 0) };
            mainListHost.Controls.Add(_grid);
            split.Panel1.Controls.Add(mainListHost);
            split.Panel2.Controls.Add(_detailTabs);
            Load += (s, e) =>
            {
                split.SplitterDistance = Math.Max(180, (int)(ClientSize.Height * 0.40));
                RefreshToolbarLayout();
            };
            Shown += (s, e) =>
            {
                RefreshToolbarLayout();
                DialogButtons.RefreshAutoSizedButtons(searchBar);
            };

            var strip = new StatusStrip();
            _status = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
            strip.Items.Add(_status);

            Controls.Add(split);
            Controls.Add(_personToolbar);
            Controls.Add(listModeBar);
            Controls.Add(searchBar);
            Controls.Add(_toolbarHost);
            Controls.Add(strip);

            ApplyListModeUi();
            ReloadMainList(null);
            UpdateStatus();
            DialogButtons.AttachAutoSizeOnShown(this);
            FormClosing += (s, e) => CloseHelpForm();
        }

        private bool BlockReadOnlyWrite() => ReadOnlyDatabaseGuard.BlockIfReadOnly(this, _config);

        private void SetMainListMode(MainListMode mode)
        {
            if (_listMode == mode) return;
            _listMode = mode;
            ApplyListModeUi();
            ReloadMainList(_txtSearch.Text.Trim());
        }

        private void ApplyListModeUi()
        {
            var persons = _listMode == MainListMode.Persons;
            _personToolbar.Visible = persons;
            _chkShowArchived.Visible = persons;
            _unitInfoGrid.Visible = !persons;
            _equipmentGrid.Visible = persons;
            _detailTabs.TabPages[0].Text = persons ? "Техника" : "Единица";
        }

        private void OnMainListSelectionChanged(object sender, EventArgs e)
        {
            if (_listMode == MainListMode.Persons)
                OnPersonSelectionChanged(sender, e);
            else
                OnEquipmentCatalogSelectionChanged(sender, e);
        }

        private void OnMainListGridBound(object sender, DataGridViewBindingCompleteEventArgs e)
        {
            if (_listMode == MainListMode.Persons)
                OnPersonGridBound(sender, e);
            else
                OnEquipmentCatalogGridBound(sender, e);
        }

        private void OnEquipmentCatalogGridBound(object sender, DataGridViewBindingCompleteEventArgs e)
        {
            if (_grid.Columns.Contains("Id"))
            {
                _grid.Columns["Id"].Visible = false;
                _grid.Columns["Id"].Width = 1;
            }

            SetEquipmentCatalogColumnOrder();
            UpdateEquipmentButtons();
        }

        private void SetEquipmentCatalogColumnOrder()
        {
            if (_listMode != MainListMode.Equipment) return;
            var order = new[]
            {
                "ФИО", "Кабинет", "Адрес", "Инв. №", "Тип", "Модель", "ViPNet Node Name", "Статус"
            };
            var idx = 0;
            foreach (var name in order)
            {
                if (!_grid.Columns.Contains(name)) continue;
                _grid.Columns[name].DisplayIndex = idx++;
            }

            if (_grid.Columns.Contains("Модель"))
                _grid.Columns["Модель"].FillWeight = 120;
        }

        private void OnEquipmentCatalogSelectionChanged(object sender, EventArgs e)
        {
            _selectedEquipmentId = null;
            _selectedPersonId = null;
            if (_grid.CurrentRow == null || _grid.CurrentRow.IsNewRow)
            {
                ClearDetailPanel();
                return;
            }

            if (!_grid.Columns.Contains("Id") || _grid.CurrentRow.Cells["Id"].Value == null ||
                _grid.CurrentRow.Cells["Id"].Value == DBNull.Value)
            {
                ClearDetailPanel();
                return;
            }

            var equipId = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            _selectedEquipmentId = equipId;
            try
            {
                _unitInfoGrid.DataSource = EquipmentDetailQuery.LoadUnitRows(_config.DatabasePath, equipId);
                _snapshotGrid.DataSource = EquipmentDetailQuery.LoadSnapshotRows(_config.DatabasePath, equipId);
                _changeLogGrid.DataSource = MovementLogQuery.LoadForEquipment(_config.DatabasePath, equipId);
                _detailTabs.TabPages[2].Text = "Журнал изменений (" + _changeLogGrid.Rows.Count + ")";
                var row = EquipmentAdminService.Load(_config.DatabasePath, equipId);
                _selectedPersonId = row?.PersonId;
            }
            catch (Exception ex)
            {
                ClearDetailPanel();
                MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            UpdateEquipmentButtons();
        }

        private void RefreshToolbarLayout()
        {
            DialogButtons.RefreshAutoSizedButtons(_toolbar);
            DialogButtons.RefreshAutoSizedButtons(_btnHelp);
            DialogButtons.RefreshAutoSizedButtons(_personToolbar);
            DialogButtons.RefreshAutoSizedButtons(_equipToolbar);
            _toolbarHost.PerformLayout();
            _toolbar.PerformLayout();
            _personToolbar.PerformLayout();
            _equipToolbar.PerformLayout();
        }

        private void OnHelp(object sender, EventArgs e) => ShowOrActivateHelp();

        private void ShowOrActivateHelp()
        {
            if (_helpForm != null && !_helpForm.IsDisposed)
            {
                if (_helpForm.WindowState == FormWindowState.Minimized)
                    _helpForm.WindowState = FormWindowState.Normal;
                _helpForm.Activate();
                return;
            }

            _helpForm = new AdminHelpForm();
            _helpForm.FormClosed += (s, e) => _helpForm = null;
            PositionHelpForm(_helpForm);
            _helpForm.Show();
        }

        private void PositionHelpForm(Form help)
        {
            if (help == null) return;
            var x = Left + Math.Max(0, (Width - help.Width) / 2);
            var y = Top + Math.Max(0, (Height - help.Height) / 2);
            var wa = Screen.FromControl(this).WorkingArea;
            if (help.Width > wa.Width) x = wa.Left;
            else if (x + help.Width > wa.Right) x = wa.Right - help.Width;
            else if (x < wa.Left) x = wa.Left;

            if (help.Height > wa.Height) y = wa.Top;
            else if (y + help.Height > wa.Bottom) y = wa.Bottom - help.Height;
            else if (y < wa.Top) y = wa.Top;

            help.StartPosition = FormStartPosition.Manual;
            help.Location = new Point(x, y);
        }

        private void CloseHelpForm()
        {
            if (_helpForm == null || _helpForm.IsDisposed) return;
            _helpForm.Close();
            _helpForm = null;
        }

        private static Button MakeButton(string text, EventHandler click)
        {
            var b = DialogButtons.MakeBarButton(text);
            b.Click += click;
            return b;
        }

        private Button MakeMenuButton(string caption, params (string Text, EventHandler Handler)[] items)
        {
            var btn = new DropdownToolbarButton(caption);
            btn.Margin = new Padding(0, 0, 8, 6);
            DialogButtons.ApplyPreferredButtonSize(btn);
            btn.Width += 10;
            var menu = new ContextMenuStrip { Font = Font };
            foreach (var entry in items)
            {
                var menuItem = new ToolStripMenuItem(entry.Text);
                menuItem.Click += entry.Handler;
                menu.Items.Add(menuItem);
            }

            btn.Click += (s, e) =>
            {
                var host = (Control)s;
                menu.Show(host, new Point(0, host.Height));
            };
            return btn;
        }

        private void OnServiceFeatureStub(object sender, EventArgs e)
        {
            MessageBox.Show(
                "Функция будет добавлена позже.",
                Text,
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }

        private void OnEquipmentRepair(object sender, EventArgs e)
        {
            try
            {
                using (var dlg = new EquipmentRepairForm(_config.DatabasePath, _readOnlyDb))
                    dlg.ShowDialog(this);
                ReloadMainList(_txtSearch.Text.Trim());
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnCartridgeRefill(object sender, EventArgs e)
        {
            try
            {
                using (var dlg = new CartridgeRefillForm(_appDir, _config))
                    dlg.ShowDialog(this);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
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
            var dbLabel = _readOnlyDb
                ? _config.NominalDatabasePath
                : DatabaseExclusiveSession.PathForSettings(_config.DatabasePath);
            var ro = _readOnlyDb ? "    [копия только чтение]" : "";
            _status.Text = "БД: " + (dbLabel ?? "") + ro + "    Экспорт справочника: " + refDir;
        }

        private void OnPersonGridBound(object sender, DataGridViewBindingCompleteEventArgs e)
        {
            if (_grid.Columns.Contains("Id"))
            {
                _grid.Columns["Id"].Visible = false;
                _grid.Columns["Id"].Width = 1;
            }

            if (_grid.Columns.Contains("IsArchived"))
            {
                _grid.Columns["IsArchived"].Visible = false;
                _grid.Columns["IsArchived"].Width = 1;
            }

            UpdatePersonActionButtons();
        }

        private void UpdatePersonActionButtons()
        {
            var hasRow = _grid.CurrentRow != null && !_grid.CurrentRow.IsNewRow &&
                         _grid.Columns.Contains("Id") &&
                         _grid.CurrentRow.Cells["Id"].Value != null &&
                         _grid.CurrentRow.Cells["Id"].Value != DBNull.Value;
            if (!hasRow)
            {
                _btnPersonCard.Enabled = false;
                _btnArchivePerson.Enabled = false;
                _btnRestorePerson.Enabled = false;
                return;
            }

            var archived = _grid.Columns.Contains("IsArchived") &&
                           _grid.CurrentRow.Cells["IsArchived"].Value != null &&
                           _grid.CurrentRow.Cells["IsArchived"].Value != DBNull.Value &&
                           Convert.ToInt32(_grid.CurrentRow.Cells["IsArchived"].Value) != 0;
            _btnRestorePerson.Enabled = archived;
            _btnPersonCard.Enabled = !archived;
            _btnArchivePerson.Enabled = !archived;
        }

        private bool TryGetSelectedPersonId(out int personId)
        {
            personId = 0;
            if (_grid.CurrentRow == null || _grid.CurrentRow.IsNewRow) return false;
            if (_grid.Columns.Contains("Id") && _grid.CurrentRow.Cells["Id"].Value != null &&
                _grid.CurrentRow.Cells["Id"].Value != DBNull.Value)
            {
                personId = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
                return true;
            }

            return false;
        }

        private void OnPersonCard(object sender, EventArgs e)
        {
            if (BlockReadOnlyWrite()) return;
            if (!TryGetSelectedPersonId(out var personId)) return;
            PersonCardRow row;
            try
            {
                row = PersonAdminService.Load(_config.DatabasePath, personId);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (row == null || row.IsArchived) return;

            IList<string> addresses;
            using (var conn = DatabaseInitializer.Open(_config.DatabasePath))
                addresses = ReferenceItemRepository.GetValues(conn, ReferenceListNames.Address);

            using (var dlg = new PersonCardForm(row, addresses))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    PersonAdminService.UpdateCard(_config.DatabasePath, personId, dlg.Fio, dlg.Kabinet,
                        dlg.Address);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }

            ReloadMainList(_txtSearch.Text.Trim());
            OnPersonSelectionChanged(null, EventArgs.Empty);
        }

        private void OnArchivePerson(object sender, EventArgs e)
        {
            if (BlockReadOnlyWrite()) return;
            if (!TryGetSelectedPersonId(out var personId)) return;
            var dr = MessageBox.Show(
                "Переместить АРМ в архив?\n\nТехника, которая была на АРМ, попадёт в «Техника вне состава» (склад не назначается автоматически).",
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (dr != DialogResult.Yes) return;

            try
            {
                PersonAdminService.Archive(_config.DatabasePath, personId);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            ReloadMainList(_txtSearch.Text.Trim());
        }

        private void OnRestorePerson(object sender, EventArgs e)
        {
            if (BlockReadOnlyWrite()) return;
            if (!TryGetSelectedPersonId(out var personId)) return;
            try
            {
                PersonAdminService.RestoreFromArchive(_config.DatabasePath, personId);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _chkShowArchived.Checked = false;
            ReloadMainList(_txtSearch.Text.Trim());
            OnPersonSelectionChanged(null, EventArgs.Empty);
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
            var ok = TryGetSelectedOnArmEquipmentId(out var equipId);
            if (_btnEquipReassign != null) _btnEquipReassign.Enabled = ok;
            if (_btnEquipWarehouse != null) _btnEquipWarehouse.Enabled = ok;
            if (_btnEquipWriteOff != null) _btnEquipWriteOff.Enabled = ok;
            if (_btnEquipEditModel != null) _btnEquipEditModel.Enabled = ok;
            if (_btnEquipEditInv != null)
                _btnEquipEditInv.Enabled = TryGetSelectedEquipmentId(out _);
            var vipOk = false;
            if (ok && TryGetSelectedEquipmentId(out equipId))
            {
                VipNetSnapshotFields vip;
                vipOk = EquipmentDetailQuery.TryLoadVipNetFields(_config.DatabasePath, equipId, out vip);
            }

            if (_btnEquipEditVipNet != null) _btnEquipEditVipNet.Enabled = vipOk;
        }

        private bool TryGetSelectedEquipmentId(out int equipmentId)
        {
            equipmentId = 0;
            if (_listMode == MainListMode.Equipment)
            {
                if (!_selectedEquipmentId.HasValue) return false;
                equipmentId = _selectedEquipmentId.Value;
                return true;
            }

            return TryGetSelectedOnArmEquipmentId(out equipmentId);
        }

        private static Button MakeEquipBarButton(string text) => DialogButtons.MakeBarButton(text);

        private bool TryGetSelectedOnArmEquipmentId(out int equipmentId)
        {
            equipmentId = 0;
            if (_listMode == MainListMode.Equipment)
            {
                if (_grid.CurrentRow == null || _grid.CurrentRow.IsNewRow) return false;
                if (!_grid.Columns.Contains("Id")) return false;
                if (_grid.Columns.Contains("Статус"))
                {
                    var st = _grid.CurrentRow.Cells["Статус"].Value as string;
                    if (!string.Equals(st, "На АРМ", StringComparison.Ordinal)) return false;
                }

                var v = _grid.CurrentRow.Cells["Id"].Value;
                if (v == null || v == DBNull.Value) return false;
                equipmentId = Convert.ToInt32(v);
                return true;
            }

            if (_equipmentGrid.CurrentRow == null || _equipmentGrid.CurrentRow.IsNewRow) return false;
            if (!_equipmentGrid.Columns.Contains("Id")) return false;
            var v2 = _equipmentGrid.CurrentRow.Cells["Id"].Value;
            if (v2 == null || v2 == DBNull.Value) return false;
            equipmentId = Convert.ToInt32(v2);
            return true;
        }

        private int? GetOwnerPersonIdForEquipActions(int equipmentId)
        {
            if (_listMode == MainListMode.Persons && _selectedPersonId.HasValue)
                return _selectedPersonId;
            var row = EquipmentAdminService.Load(_config.DatabasePath, equipmentId);
            return row?.PersonId;
        }

        private string GetSelectedEquipInventoryNumber()
        {
            if (_listMode == MainListMode.Equipment && _grid.CurrentRow != null)
                return _grid.CurrentRow.Cells["Инв. №"].Value as string ?? "";
            if (_equipmentGrid.CurrentRow != null)
                return _equipmentGrid.CurrentRow.Cells["Инв. №"].Value as string ?? "";
            return "";
        }

        private void RefreshAfterEquipmentAction()
        {
            ReloadMainList(_txtSearch.Text.Trim());
            if (_listMode == MainListMode.Equipment)
                OnEquipmentCatalogSelectionChanged(null, EventArgs.Empty);
            else
                OnPersonSelectionChanged(null, EventArgs.Empty);
        }

        private void OnEquipReassign(object sender, EventArgs e)
        {
            if (BlockReadOnlyWrite()) return;
            if (!TryGetSelectedOnArmEquipmentId(out var equipId)) return;
            var ownerPersonId = GetOwnerPersonIdForEquipActions(equipId);
            if (!ownerPersonId.HasValue) return;
            var inv = GetSelectedEquipInventoryNumber();
            using (var pick = new PersonSelectForm(_config.DatabasePath, "Перестановка техники",
                       "Новый сотрудник:"))
            {
                if (pick.ShowDialog(this) != DialogResult.OK || !pick.SelectedPersonId.HasValue) return;
                if (pick.SelectedPersonId.Value == ownerPersonId.Value)
                {
                    MessageBox.Show("Выберите другого сотрудника.", Text, MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    return;
                }

                var armIssues = ArmCompletenessChecker.ValidateEquipmentMove(_config.DatabasePath, equipId,
                    ownerPersonId.Value, pick.SelectedPersonId.Value);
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
                    RefreshAfterEquipmentAction();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void OnEquipWarehouse(object sender, EventArgs e)
        {
            if (BlockReadOnlyWrite()) return;
            if (!TryGetSelectedOnArmEquipmentId(out var equipId)) return;
            var ownerPersonId = GetOwnerPersonIdForEquipActions(equipId);
            if (!ownerPersonId.HasValue) return;
            var inv = GetSelectedEquipInventoryNumber();
            var armIssues = ArmCompletenessChecker.ValidateRemovalFromPerson(_config.DatabasePath, equipId,
                ownerPersonId.Value);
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
                    RefreshAfterEquipmentAction();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void OnEquipWriteOff(object sender, EventArgs e)
        {
            if (BlockReadOnlyWrite()) return;
            if (!TryGetSelectedOnArmEquipmentId(out var equipId)) return;
            var ownerPersonId = GetOwnerPersonIdForEquipActions(equipId);
            if (!ownerPersonId.HasValue) return;
            var inv = GetSelectedEquipInventoryNumber();
            var armIssues = ArmCompletenessChecker.ValidateRemovalFromPerson(_config.DatabasePath, equipId,
                ownerPersonId.Value);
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
                RefreshAfterEquipmentAction();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OnEquipEditInv(object sender, EventArgs e)
        {
            if (BlockReadOnlyWrite()) return;
            if (!TryGetSelectedEquipmentId(out var equipId)) return;
            var inv = GetSelectedEquipInventoryNumber();
            using (var prompt = new TextPromptForm("Инвентарный номер", "Новый инв. № (было: " + inv + ")", inv))
            {
                if (prompt.ShowDialog(this) != DialogResult.OK) return;
                var newInv = (prompt.Value ?? "").Trim();
                if (string.Equals(newInv, inv.Trim(), StringComparison.Ordinal))
                    return;

                var dr = MessageBox.Show(
                    "Сменить инв. № с «" + inv + "» на «" + newInv + "»?",
                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (dr != DialogResult.Yes) return;
                try
                {
                    EquipmentAdminService.UpdateInventoryNumber(_config.DatabasePath, equipId, newInv);
                    RefreshAfterEquipmentAction();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void OnEquipEditModel(object sender, EventArgs e)
        {
            if (BlockReadOnlyWrite()) return;
            if (!TryGetSelectedOnArmEquipmentId(out var equipId)) return;
            var inv = GetSelectedEquipInventoryNumber();
            string current;
            if (_listMode == MainListMode.Equipment)
            {
                var row = EquipmentAdminService.Load(_config.DatabasePath, equipId);
                current = row?.Model ?? "";
            }
            else
                current = _equipmentGrid.CurrentRow.Cells["Модель"].Value as string ?? "";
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
                    RefreshAfterEquipmentAction();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void OnEquipEditVipNet(object sender, EventArgs e)
        {
            if (BlockReadOnlyWrite()) return;
            if (!TryGetSelectedEquipmentId(out var equipId)) return;
            VipNetSnapshotFields initial;
            if (!EquipmentDetailQuery.TryLoadVipNetFields(_config.DatabasePath, equipId, out initial))
                return;

            using (var dlg = new VipNetEditForm(initial))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK || dlg.Fields == null) return;
                try
                {
                    ScanSnapshotVipNetService.UpdateVipNet(_config.DatabasePath, equipId, dlg.Fields);
                    RefreshAfterEquipmentAction();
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

        private static void ConfigureChangeLogGrid(DataGridView grid)
        {
            grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
            grid.RowTemplate.MinimumHeight = 26;
        }

        private void OnChangeLogGridBound(object sender, DataGridViewBindingCompleteEventArgs e)
        {
            foreach (DataGridViewColumn col in _changeLogGrid.Columns)
                col.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            if (_changeLogGrid.Columns.Contains("Детали"))
                _changeLogGrid.Columns["Детали"].FillWeight = 240;
            ResizeChangeLogRows();
        }

        private void OnChangeLogColumnWidthChanged(object sender, DataGridViewColumnEventArgs e) =>
            ResizeChangeLogRows();

        private void ResizeChangeLogRows()
        {
            if (_changeLogGrid.Rows.Count == 0) return;
            _changeLogGrid.AutoResizeRows(DataGridViewAutoSizeRowsMode.AllCells);
        }

        private void OnPersonSelectionChanged(object sender, EventArgs e)
        {
            _selectedPersonId = null;
            _selectedEquipmentId = null;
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

            UpdatePersonActionButtons();
        }

        private void ClearDetailPanel()
        {
            _selectedEquipmentId = null;
            _equipmentGrid.DataSource = null;
            _unitInfoGrid.DataSource = null;
            _snapshotGrid.DataSource = null;
            _changeLogGrid.DataSource = null;
            _detailTabs.TabPages[0].Text = "Техника";
            _detailTabs.TabPages[2].Text = "Журнал изменений";
        }

        private void ReloadMainList(string filter)
        {
            if (_listMode == MainListMode.Equipment)
            {
                ReloadEquipmentCatalog(filter);
                return;
            }

            ReloadPersonList(filter);
        }

        private void ReloadEquipmentCatalog(string filter)
        {
            try
            {
                _grid.DataSource = EquipmentCatalogQuery.LoadAll(_config.DatabasePath, filter,
                    _chkSearchInChangeLog.Checked);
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

        private void ReloadPersonList(string filter)
        {
            try
            {
                var showArchived = _chkShowArchived.Checked;
                using (var conn = DatabaseInitializer.Open(_config.DatabasePath))
                using (var cmd = conn.CreateCommand())
                {
                    var archiveFilter = showArchived ? "" : " AND COALESCE(p.IsArchived, 0) = 0";
                    if (string.IsNullOrWhiteSpace(filter))
                    {
                        cmd.CommandText =
                            @"SELECT p.Id, p.Fio AS ""ФИО"", p.Kabinet AS ""Кабинет"", p.Address AS ""Адрес"",
                                     p.LastScanDate AS ""Дата сбора"",
                                     (SELECT COUNT(*) FROM Equipment e WHERE e.PersonId = p.Id AND e.Status = 'OnArm') AS ""Ед. техники"",
                                     COALESCE(p.IsArchived, 0) AS IsArchived
                              FROM Person p
                              WHERE 1=1" + archiveFilter + @"
                              ORDER BY p.Fio";
                    }
                    else
                    {
                        var fioMatch = MainListSearchSql.FioWordMatch("p.Fio");
                        var journalClause = "";
                        if (_chkSearchInChangeLog.Checked)
                        {
                            journalClause = @" OR EXISTS (
                                      SELECT 1 FROM Equipment ex
                                      LEFT JOIN EquipmentInventoryHistory hx ON hx.EquipmentId = ex.Id
                                      WHERE ex.PersonId = p.Id
                                        AND (hx.OldInventoryNumber LIKE @f OR hx.NewInventoryNumber LIKE @f))
                                  OR EXISTS (
                                      SELECT 1 FROM EquipmentMovementLog m
                                      WHERE (m.FromPersonId = p.Id OR m.ToPersonId = p.Id
                                             OR m.EquipmentId IN (SELECT Id FROM Equipment WHERE PersonId = p.Id))
                                        AND (m.InventoryNumber LIKE @f
                                             OR m.FromText LIKE @f
                                             OR m.ToText LIKE @f
                                             OR IFNULL(m.Details, '') LIKE @f))";
                        }

                        cmd.CommandText =
                            @"SELECT DISTINCT p.Id, p.Fio AS ""ФИО"", p.Kabinet AS ""Кабинет"", p.Address AS ""Адрес"",
                                     p.LastScanDate AS ""Дата сбора"",
                                     (SELECT COUNT(*) FROM Equipment e2 WHERE e2.PersonId = p.Id AND e2.Status = 'OnArm') AS ""Ед. техники"",
                                     COALESCE(p.IsArchived, 0) AS IsArchived
                              FROM Person p
                              LEFT JOIN Equipment eq ON eq.PersonId = p.Id AND eq.Status = 'OnArm'
                              WHERE (" + fioMatch + @" OR eq.InventoryNumber LIKE @f" + journalClause + @"
                                  OR EXISTS (
                                      SELECT 1 FROM Equipment ex
                                      INNER JOIN ScanSnapshot sx ON sx.EquipmentId = ex.Id
                                      WHERE ex.PersonId = p.Id AND ex.Status = 'OnArm'
                                        AND sx.VipNetNodeName LIKE @f))" + archiveFilter + @"
                              ORDER BY p.Fio";
                        MainListSearchSql.BindFioAndContainsFilter(cmd, filter);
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
            if (BlockReadOnlyWrite()) return;
            using (var dlg = new OpenFileDialog
            {
                Filter = "CSV inventory|*.csv|Excel — техника вне состава|*.xlsx|Все|*.*",
                Title = "Импорт: inventory.csv или XLSX техники вне состава АРМ"
            })
            {
                if (dlg.ShowDialog() != DialogResult.OK) return;

                ImportResult importResult;
                var isXlsx = string.Equals(Path.GetExtension(dlg.FileName), ".xlsx", StringComparison.OrdinalIgnoreCase);
                try
                {
                    if (isXlsx)
                        importResult = OutOfArmXlsxImportService.ImportFromFile(_config.DatabasePath, dlg.FileName);
                    else
                    {
                        var force = false;
                        if (InventoryImportService.IsFileAlreadyImported(_config.DatabasePath, dlg.FileName))
                        {
                            var dr = MessageBox.Show(
                                "Этот файл уже импортировался (тот же хэш). Повторить импорт?\nСтроки с тем же ФИО и датой сбора будут пропущены.",
                                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                            if (dr != DialogResult.Yes) return;
                            force = true;
                        }

                        importResult = InventoryImportService.ImportFromFile(_config.DatabasePath, dlg.FileName, force);
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Ошибка импорта:\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                if (importResult.Errors.Count > 0)
                {
                    var errText = string.Join(Environment.NewLine, importResult.Errors);
                    if (importResult.RowsApplied > 0)
                        errText += Environment.NewLine + Environment.NewLine + "Часть строк могла быть записана до ошибки.";
                    MessageBox.Show(errText, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    if (importResult.RowsApplied == 0) return;
                }

                var msg = "Всего строк: " + importResult.RowsTotal +
                          "\nПрименено: " + importResult.RowsApplied +
                          "\nПропущено: " + importResult.RowsSkipped;
                if (!isXlsx && importResult.RenameSucceeded)
                    msg += "\n\nФайл переименован:\n" + importResult.JournalPath;
                else if (!isXlsx && !string.IsNullOrEmpty(importResult.RenameError))
                    msg += "\n\n" + importResult.RenameError;

                if (importResult.Warnings.Count > 0)
                    msg += "\n\n" + string.Join("\n", importResult.Warnings);

                var importIcon = MessageBoxIcon.Information;
                if (importResult.Warnings.Count > 0 || (!isXlsx && !importResult.RenameSucceeded))
                    importIcon = MessageBoxIcon.Warning;

                MessageBox.Show(msg, Text, MessageBoxButtons.OK, importIcon);

                if (!isXlsx)
                {
                    var armDlg = new List<string>();
                    foreach (var w in importResult.Warnings)
                        if (w.IndexOf("неполн", StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                            w.IndexOf("АРМ", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            w.IndexOf("монитор", StringComparison.CurrentCultureIgnoreCase) >= 0)
                            armDlg.Add(w);
                    if (armDlg.Count > 0)
                        IncompleteArmWarningForm.ShowWarning(this, armDlg);
                }

                ReloadMainList(_txtSearch.Text.Trim());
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
                           _appDir,
                           _config.ReadOnlyDatabaseSnapshot))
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
                using (var dlg = new DispositionForm(_config.DatabasePath, _config.ReadOnlyDatabaseSnapshot))
                {
                    dlg.ShowDialog(this);
                }

                ReloadMainList(_txtSearch.Text.Trim());
                if (_selectedPersonId.HasValue)
                    OnPersonSelectionChanged(null, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OnIntegrityChecks(object sender, EventArgs e)
        {
            using (var dlg = new IntegrityChecksForm(_config.DatabasePath))
                dlg.ShowDialog(this);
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
                var copyPath = _readOnlyDb ? _config.DatabasePath : null;
                _config = AdminConfig.Load(_appDir);
                if (_readOnlyDb)
                {
                    _config.ReadOnlyDatabaseSnapshot = true;
                    _config.DatabasePath = copyPath;
                }
                else
                {
                    try
                    {
                        DatabaseInitializer.EnsureCreated(_config.DatabasePath);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }
                }

                ReloadMainList(_txtSearch.Text.Trim());
                UpdateStatus();
            }
        }
    }
}