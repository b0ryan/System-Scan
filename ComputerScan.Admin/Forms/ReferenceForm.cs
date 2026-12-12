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
        private readonly ListBox _warehouses;
        private readonly TabControl _tabs;

        private ListBox _activeList;
        private string _activeListName;

        public ReferenceForm(string databasePath, string exportFolder, string appDir)
        {
            _databasePath = databasePath;
            _exportFolder = exportFolder;

            Text = "Справочник";
            MinimumSize = new Size(520, 440);
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9f);
            AutoScaleMode = AutoScaleMode.Font;
            AutoScaleDimensions = new SizeF(96F, 96F);
            ClientSize = new Size(560, 420);

            try
            {
                ReferenceSeedService.TrySeedFromExample(appDir, _databasePath);
            }
            catch
            {
                /* seed optional */
            }

            _tabs = new TabControl { Dock = DockStyle.Fill };

            var tabTypes = new TabPage("Тип техники");
            _types = CreateListOnlyTab(tabTypes);
            _tabs.TabPages.Add(tabTypes);

            var tabAddr = new TabPage("Адреса");
            _addresses = CreateListOnlyTab(tabAddr);
            _tabs.TabPages.Add(tabAddr);

            var tabWh = new TabPage("Склады");
            _warehouses = CreateListOnlyTab(tabWh, "Только для админки (в CSV клиента не экспортируется).");
            _tabs.TabPages.Add(tabWh);

            _tabs.SelectedIndexChanged += (s, e) => UpdateActiveListFromTab();

            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 96, Padding = new Padding(12, 8, 12, 12) };

            var rowEdit = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 36,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false
            };
            var btnAdd = new Button { Text = "Добавить…", AutoSize = true, Margin = new Padding(0, 0, 8, 0) };
            var btnRen = new Button { Text = "Переименовать…", AutoSize = true, Margin = new Padding(0, 0, 8, 0) };
            var btnDel = new Button { Text = "Удалить", AutoSize = true };
            btnAdd.Click += (s, e) => AddItem();
            btnRen.Click += (s, e) => RenameItem();
            btnDel.Click += (s, e) => DeleteItem();
            rowEdit.Controls.Add(btnAdd);
            rowEdit.Controls.Add(btnRen);
            rowEdit.Controls.Add(btnDel);

            var rowMain = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 36,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false
            };
            var btnExport = new Button { Text = "Сохранить и экспорт…", AutoSize = true, Margin = new Padding(0, 0, 12, 0) };
            var btnClose = new Button { Text = "Закрыть", DialogResult = DialogResult.Cancel, AutoSize = true };
            btnExport.Click += OnExport;
            rowMain.Controls.Add(btnExport);
            rowMain.Controls.Add(btnClose);

            bottom.Controls.Add(rowMain);
            bottom.Controls.Add(rowEdit);

            Controls.Add(_tabs);
            Controls.Add(bottom);
            CancelButton = btnClose;

            UpdateActiveListFromTab();
            ReloadAll();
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
                default:
                    _activeList = _warehouses;
                    _activeListName = ReferenceListNames.Warehouse;
                    break;
            }
        }

        private void ReloadAll()
        {
            ReloadList(_types, ReferenceListNames.EquipmentType);
            ReloadList(_addresses, ReferenceListNames.Address);
            ReloadList(_warehouses, ReferenceListNames.Warehouse);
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

        private void AddItem()
        {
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