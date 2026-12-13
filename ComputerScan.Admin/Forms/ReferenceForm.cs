using System;
using System.Drawing;
using System.Windows.Forms;
using ComputerScan.Admin.Data;
using ComputerScan.Admin.Services;

namespace ComputerScan.Admin.Forms
{
    public sealed class ReferenceForm : Form
    {
        private readonly string _databasePath;
        private readonly string _exportFolder;

        private readonly ListBox _types;
        private readonly ListBox _addresses;
        private readonly DataGridView _warehouseGrid;
        private readonly TabControl _tabs;

        private ListBox _activeList;
        private string _activeListName;
        private readonly bool _readOnlyDb;
        private readonly DataGridView _cartridgeGrid;
        private readonly Button _btnAdd;
        private readonly Button _btnRen;
        private readonly Button _btnDel;

        public ReferenceForm(string databasePath, string exportFolder, string appDir, bool readOnlyDatabase = false)
        {
            _databasePath = databasePath;
            _exportFolder = exportFolder;
            _readOnlyDb = readOnlyDatabase;

            Text = "Справочник";
            MinimumSize = new Size(520, 440);
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9f);
            AutoScaleMode = AutoScaleMode.Font;
            AutoScaleDimensions = new SizeF(96F, 96F);
            ClientSize = new Size(560, 420);

            if (!_readOnlyDb)
            {
                try
                {
                    ReferenceSeedService.TrySeedFromExample(appDir, _databasePath);
                }
                catch
                {
                    /* seed optional */
                }
            }

            _tabs = new TabControl { Dock = DockStyle.Fill };

            var tabTypes = new TabPage("Тип техники");
            _types = CreateListOnlyTab(tabTypes);
            _tabs.TabPages.Add(tabTypes);

            var tabAddr = new TabPage("Адреса");
            _addresses = CreateListOnlyTab(tabAddr);
            _tabs.TabPages.Add(tabAddr);

            var tabWh = new TabPage("Склады");
            _warehouseGrid = CreateWarehouseTab(tabWh,
                "Только для приложения администратора (в CSV приложения сотрудника не экспортируется).");
            _tabs.TabPages.Add(tabWh);

            var tabCartridges = new TabPage("Картриджи");
            tabCartridges.Padding = new Padding(8);
            var cartridgeHost = new Panel { Dock = DockStyle.Fill };
            var cartridgeNote = new Label
            {
                Text =
                    "Каталог модель принтера — картридж — аналог. Только для админки, в клиентский CSV не экспортируется.",
                Dock = DockStyle.Top,
                AutoSize = true,
                MaximumSize = new Size(520, 0),
                Padding = new Padding(0, 0, 0, 6)
            };
            _cartridgeGrid = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false,
                MultiSelect = false
            };
            DataGridViewLayoutHelper.ApplyStandardHeaders(_cartridgeGrid);
            cartridgeHost.Controls.Add(_cartridgeGrid);
            cartridgeHost.Controls.Add(cartridgeNote);
            tabCartridges.Controls.Add(cartridgeHost);
            _tabs.TabPages.Add(tabCartridges);

            _tabs.SelectedIndexChanged += (s, e) =>
            {
                UpdateActiveListFromTab();
                UpdateListButtonsForTab();
            };

            var bottom = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Padding = new Padding(12, 10, 12, 12)
            };
            _btnAdd = DialogButtons.MakeBarButton("Добавить");
            _btnRen = DialogButtons.MakeBarButton("Переименовать");
            _btnDel = DialogButtons.MakeBarButton("Удалить");
            var btnExport = DialogButtons.MakeBarButton("Сохранить и экспорт");
            var btnClose = DialogButtons.MakeBarButton("Закрыть");
            btnClose.DialogResult = DialogResult.Cancel;
            _btnAdd.Click += (s, e) => AddItem();
            _btnRen.Click += (s, e) => RenameItem();
            _btnDel.Click += (s, e) => DeleteItem();
            btnExport.Click += OnExport;
            bottom.Controls.Add(_btnAdd);
            bottom.Controls.Add(_btnRen);
            bottom.Controls.Add(_btnDel);
            bottom.Controls.Add(btnExport);
            bottom.Controls.Add(btnClose);

            Controls.Add(_tabs);
            Controls.Add(bottom);
            CancelButton = btnClose;

            DialogButtons.AttachAutoSizeOnShown(this);
            UpdateActiveListFromTab();
            UpdateListButtonsForTab();
            ReloadAll();
        }

        private bool IsCartridgeTab() => _tabs.SelectedIndex == 3;

        private bool IsWarehouseTab() => _tabs.SelectedIndex == 2;

        private void UpdateListButtonsForTab()
        {
            var cartridge = IsCartridgeTab();
            var warehouse = IsWarehouseTab();
            _btnRen.Text = cartridge || warehouse ? "Изменить" : "Переименовать";
        }

        private static ListBox CreateListOnlyTab(TabPage page, string topNote = null)
        {
            page.Padding = new Padding(8);
            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = string.IsNullOrEmpty(topNote) ? 1 : 2
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            var row = 0;
            if (!string.IsNullOrEmpty(topNote))
            {
                grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 28f));
                grid.Controls.Add(new Label
                {
                    Text = topNote,
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleLeft
                }, 0, row++);
            }

            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            var list = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
            grid.Controls.Add(list, 0, row);
            page.Controls.Add(grid);
            return list;
        }

        private DataGridView CreateWarehouseTab(TabPage page, string topNote)
        {
            page.Padding = new Padding(8);
            var host = new Panel { Dock = DockStyle.Fill };
            var note = new Label
            {
                Text = topNote,
                Dock = DockStyle.Top,
                AutoSize = true,
                MaximumSize = new Size(520, 0),
                Padding = new Padding(0, 0, 0, 6)
            };
            var grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false,
                MultiSelect = false
            };
            DataGridViewLayoutHelper.ApplyStandardHeaders(grid);
            host.Controls.Add(grid);
            host.Controls.Add(note);
            page.Controls.Add(host);
            return grid;
        }

        private void UpdateActiveListFromTab()
        {
            if (_tabs.SelectedTab == null) return;
            var idx = _tabs.SelectedIndex;
            switch (idx)
            {
                case 0:
                    _activeList = _types;
                    _activeListName = ReferenceListNames.EquipmentType;
                    break;
                case 1:
                    _activeList = _addresses;
                    _activeListName = ReferenceListNames.Address;
                    break;
                case 2:
                    _activeList = null;
                    _activeListName = ReferenceListNames.Warehouse;
                    break;
                default:
                    _activeList = null;
                    _activeListName = null;
                    break;
            }
        }

        private void ReloadAll()
        {
            ReloadList(_types, ReferenceListNames.EquipmentType);
            ReloadList(_addresses, ReferenceListNames.Address);
            ReloadWarehouses();
            ReloadCartridgeGrid();
        }

        private void ReloadWarehouses()
        {
            var t = new System.Data.DataTable();
            t.Columns.Add("Name", typeof(string));
            t.Columns.Add("Склад", typeof(string));
            t.Columns.Add("Адрес", typeof(string));
            t.Columns["Name"].ColumnMapping = System.Data.MappingType.Hidden;
            using (var conn = DatabaseInitializer.Open(_databasePath))
            {
                foreach (var row in WarehouseRefRepository.ListAll(conn))
                    t.Rows.Add(row.Name, row.Name, row.Address ?? "");
            }

            _warehouseGrid.DataSource = t;
        }

        private WarehouseRefRow SelectedWarehouseRow()
        {
            if (_warehouseGrid.CurrentRow == null) return null;
            var name = _warehouseGrid.CurrentRow.Cells["Name"].Value;
            if (name == null || name == DBNull.Value) return null;
            using (var conn = DatabaseInitializer.Open(_databasePath))
            {
                foreach (var row in WarehouseRefRepository.ListAll(conn))
                    if (string.Equals(row.Name, name.ToString(), StringComparison.CurrentCultureIgnoreCase))
                        return row;
            }

            return null;
        }

        private void ReloadCartridgeGrid()
        {
            var t = new System.Data.DataTable();
            t.Columns.Add("Id", typeof(int));
            t.Columns.Add("Модель принтера", typeof(string));
            t.Columns.Add("Картридж", typeof(string));
            t.Columns.Add("Аналог", typeof(string));
            t.Columns["Id"].ColumnMapping = System.Data.MappingType.Hidden;
            using (var conn = DatabaseInitializer.Open(_databasePath))
            {
                foreach (var row in CartridgeCatalogRepository.ListAll(conn))
                    t.Rows.Add(row.Id, row.PrinterModel, row.CartridgeName, row.CartridgeAnalog);
            }

            _cartridgeGrid.DataSource = t;
        }

        private CartridgeCatalogRow SelectedCartridgeRow()
        {
            if (_cartridgeGrid.CurrentRow == null) return null;
            var id = _cartridgeGrid.CurrentRow.Cells["Id"].Value;
            if (id == null || id == DBNull.Value) return null;
            var catId = Convert.ToInt32(id);
            using (var conn = DatabaseInitializer.Open(_databasePath))
            {
                foreach (var row in CartridgeCatalogRepository.ListAll(conn))
                    if (row.Id == catId) return row;
            }

            return null;
        }

        private void ReloadList(ListBox list, string listName)
        {
            list.Items.Clear();
            using (var conn = DatabaseInitializer.Open(_databasePath))
            {
                foreach (var v in ReferenceItemRepository.GetValues(conn, listName))
                    list.Items.Add(v);
            }
        }

        private bool BlockWrite() =>
            ReadOnlyDatabaseGuard.BlockIfReadOnly(this, new AdminConfig { ReadOnlyDatabaseSnapshot = _readOnlyDb });

        private void AddItem()
        {
            if (BlockWrite()) return;
            if (IsCartridgeTab())
            {
                AddCartridge();
                return;
            }

            if (IsWarehouseTab())
            {
                AddWarehouse();
                return;
            }

            if (_activeList == null) return;
            using (var dlg = new TextPromptForm("Добавить", "Новое значение:", ""))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    using (var conn = DatabaseInitializer.Open(_databasePath))
                        ReferenceItemRepository.Add(conn, _activeListName, dlg.Value);
                    ReloadList(_activeList, _activeListName);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void RenameItem()
        {
            if (BlockWrite()) return;
            if (IsCartridgeTab())
            {
                EditCartridge();
                return;
            }

            if (IsWarehouseTab())
            {
                EditWarehouse();
                return;
            }

            if (_activeList?.SelectedItem == null) return;
            var oldVal = _activeList.SelectedItem.ToString();
            using (var dlg = new TextPromptForm("Переименовать", "Новое значение:", oldVal))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    using (var conn = DatabaseInitializer.Open(_databasePath))
                        ReferenceItemRepository.Rename(conn, _activeListName, oldVal, dlg.Value);
                    ReloadList(_activeList, _activeListName);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void DeleteItem()
        {
            if (BlockWrite()) return;
            if (IsCartridgeTab())
            {
                DeleteCartridge();
                return;
            }

            if (IsWarehouseTab())
            {
                DeleteWarehouse();
                return;
            }

            if (_activeList?.SelectedItem == null) return;
            var val = _activeList.SelectedItem.ToString();
            if (MessageBox.Show("Удалить «" + val + "»?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) !=
                DialogResult.Yes) return;
            try
            {
                using (var conn = DatabaseInitializer.Open(_databasePath))
                    ReferenceItemRepository.Delete(conn, _activeListName, val);
                ReloadList(_activeList, _activeListName);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void AddWarehouse()
        {
            using (var dlg = new WarehouseEditForm(_databasePath, "Добавить", "", ""))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    using (var conn = DatabaseInitializer.Open(_databasePath))
                    {
                        ReferenceItemRepository.Add(conn, ReferenceListNames.Warehouse, dlg.WarehouseName);
                        WarehouseRefRepository.Upsert(conn, dlg.WarehouseName, dlg.Address);
                    }

                    ReloadWarehouses();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void EditWarehouse()
        {
            var row = SelectedWarehouseRow();
            if (row == null) return;
            using (var dlg = new WarehouseEditForm(_databasePath, "Изменить", row.Name, row.Address))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    using (var conn = DatabaseInitializer.Open(_databasePath))
                    {
                        if (!string.Equals(row.Name, dlg.WarehouseName, StringComparison.CurrentCultureIgnoreCase))
                        {
                            ReferenceItemRepository.Rename(conn, ReferenceListNames.Warehouse, row.Name,
                                dlg.WarehouseName);
                            WarehouseRefRepository.Rename(conn, row.Name, dlg.WarehouseName);
                        }

                        WarehouseRefRepository.Upsert(conn, dlg.WarehouseName, dlg.Address);
                    }

                    ReloadWarehouses();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void DeleteWarehouse()
        {
            var row = SelectedWarehouseRow();
            if (row == null) return;
            if (MessageBox.Show("Удалить склад «" + row.Name + "»?", Text, MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question) != DialogResult.Yes) return;
            try
            {
                using (var conn = DatabaseInitializer.Open(_databasePath))
                {
                    ReferenceItemRepository.Delete(conn, ReferenceListNames.Warehouse, row.Name);
                    WarehouseRefRepository.Delete(conn, row.Name);
                }

                ReloadWarehouses();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void AddCartridge()
        {
            using (var dlg = new CartridgeCatalogEditForm("", "", "", false))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                if (dlg.PrinterModel.Length == 0 || dlg.CartridgeName.Length == 0)
                {
                    MessageBox.Show("Укажите модель принтера и название картриджа.", Text, MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    return;
                }

                try
                {
                    using (var conn = DatabaseInitializer.Open(_databasePath))
                        CartridgeCatalogRepository.Insert(conn, dlg.PrinterModel, dlg.CartridgeName,
                            dlg.CartridgeAnalog);
                    ReloadCartridgeGrid();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void EditCartridge()
        {
            var row = SelectedCartridgeRow();
            if (row == null) return;
            using (var dlg = new CartridgeCatalogEditForm(row.PrinterModel, row.CartridgeName, row.CartridgeAnalog,
                       true))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                if (dlg.PrinterModel.Length == 0 || dlg.CartridgeName.Length == 0)
                {
                    MessageBox.Show("Укажите модель принтера и название картриджа.", Text, MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    return;
                }

                try
                {
                    using (var conn = DatabaseInitializer.Open(_databasePath))
                        CartridgeCatalogRepository.Update(conn, row.Id, dlg.PrinterModel, dlg.CartridgeName,
                            dlg.CartridgeAnalog);
                    ReloadCartridgeGrid();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void DeleteCartridge()
        {
            var row = SelectedCartridgeRow();
            if (row == null) return;
            var label = row.PrinterModel + " / " + row.CartridgeName;
            if (MessageBox.Show("Удалить «" + label + "»?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) !=
                DialogResult.Yes) return;
            try
            {
                using (var conn = DatabaseInitializer.Open(_databasePath))
                    CartridgeCatalogRepository.Delete(conn, row.Id);
                ReloadCartridgeGrid();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OnExport(object sender, EventArgs e)
        {
            try
            {
                var path = ReferenceExportService.ExportForClient(_databasePath, _exportFolder);
                MessageBox.Show("Справочник экспортирован:\n" + path, Text, MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}