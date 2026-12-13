using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using ComputerScan.Admin.Data;
using ComputerScan.Admin.Services;

namespace ComputerScan.Admin.Forms
{
    public sealed class CartridgeRefillForm : Form
    {
        private readonly string _appDir;
        private readonly AdminConfig _config;
        private readonly string _databasePath;
        private readonly bool _readOnlyDb;

        private readonly ComboBox _cmbAddress;
        private readonly TextBox _txtFio;
        private readonly TextBox _txtInv;
        private readonly TextBox _txtModel;
        private readonly ComboBox _cmbCartridge;
        private readonly TextBox _txtAnalog;
        private readonly NumericUpDown _numQty;
        private readonly DataGridView _grid;
        private TableLayoutPanel _searchRowHost;
        private TableLayoutPanel _entryRowHost;

        public CartridgeRefillForm(string appDir, AdminConfig config)
        {
            _appDir = appDir;
            _config = config;
            _databasePath = config.DatabasePath;
            _readOnlyDb = config.ReadOnlyDatabaseSnapshot;

            Text = "Заправка картриджей";
            MinimumSize = new Size(900, 520);
            ClientSize = new Size(960, 560);
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9f);

            var top = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                ColumnCount = 4,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(8, 8, 8, 16)
            };
            _searchRowHost = top;
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40f));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60f));
            const int searchGap = 14;
            top.RowStyles.Add(new RowStyle(SizeType.Absolute, 32f));
            top.RowStyles.Add(new RowStyle(SizeType.Absolute, 48f));

            _cmbAddress = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, Margin = new Padding(0, 2, 0, 0) };
            LoadAddresses();
            SelectSavedAddress();

            _txtFio = new TextBox { Dock = DockStyle.Fill, Margin = new Padding(0, searchGap, 8, 0) };
            _txtInv = new TextBox { Dock = DockStyle.Fill, Margin = new Padding(0, searchGap, 8, 0) };
            var btnFind = DialogButtons.MakeBarButton("Найти принтер");
            DialogButtons.ApplyPreferredButtonSize(btnFind);
            btnFind.Margin = new Padding(0, searchGap, 0, 0);
            btnFind.Anchor = AnchorStyles.Left;
            btnFind.Click += OnFindPrinter;
            HookFindOnEnter(_txtFio);
            HookFindOnEnter(_txtInv);

            top.Controls.Add(MakeFldLbl("Адрес отделения", topGap: 0), 0, 0);
            top.Controls.Add(_cmbAddress, 1, 0);
            top.SetColumnSpan(_cmbAddress, 3);
            top.RowCount = 2;
            top.Controls.Add(MakeFldLbl("ФИО", topGap: searchGap), 0, 1);
            top.Controls.Add(_txtFio, 1, 1);
            top.Controls.Add(MakeFldLbl("Инв. №", topGap: searchGap), 2, 1);
            var invPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                Margin = new Padding(0)
            };
            invPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            invPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            invPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            invPanel.Controls.Add(_txtInv, 0, 0);
            invPanel.Controls.Add(btnFind, 1, 0);
            top.Controls.Add(invPanel, 3, 1);
            _cmbAddress.SelectedIndexChanged += (s, e) => SaveLastAddress();

            var entry = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                ColumnCount = 5,
                RowCount = 2,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(8, 0, 8, 8)
            };
            _entryRowHost = entry;
            entry.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24f));
            entry.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24f));
            entry.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22f));
            entry.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 14f));
            entry.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            entry.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            entry.RowStyles.Add(new RowStyle(SizeType.Absolute, 36f));
            _txtModel = new TextBox { Dock = DockStyle.Fill };
            _cmbCartridge = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
            _txtAnalog = new TextBox { Dock = DockStyle.Fill, ReadOnly = true };
            _numQty = new NumericUpDown { Minimum = 1, Maximum = 999, Value = 1, Dock = DockStyle.Left, Width = 70 };
            var btnAddLine = DialogButtons.MakeBarButton("Добавить");
            DialogButtons.ApplyPreferredButtonSize(btnAddLine);
            btnAddLine.Margin = new Padding(12, 0, 0, 0);
            btnAddLine.Dock = DockStyle.None;
            btnAddLine.Anchor = AnchorStyles.Left;
            btnAddLine.Click += OnAddLine;
            _cmbCartridge.SelectedIndexChanged += (s, e) => SyncAnalogFromCartridge();

            AddEntryColumn(entry, 0, "Модель принтера", _txtModel);
            AddEntryColumn(entry, 1, "Картридж", _cmbCartridge);
            AddEntryColumn(entry, 2, "Аналог", _txtAnalog);
            AddEntryColumn(entry, 3, "Кол-во", _numQty, gapAfter: 6);
            entry.Controls.Add(new Panel { Height = 1 }, 4, 0);
            var btnCell = new Panel { Dock = DockStyle.Fill, Margin = new Padding(12, 0, 0, 0) };
            btnCell.Controls.Add(btnAddLine);
            btnAddLine.Top = Math.Max(0, (btnCell.Height - btnAddLine.Height) / 2);
            btnAddLine.Left = 0;
            btnCell.Resize += (s, e) =>
            {
                btnAddLine.Top = Math.Max(0, (btnCell.Height - btnAddLine.Height) / 2);
            };
            entry.Controls.Add(btnCell, 4, 1);

            _grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false
            };
            DataGridViewLayoutHelper.ApplyStandardHeaders(_grid);

            var bottom = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                Padding = new Padding(8, 8, 8, 10),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true
            };
            var btnRemove = DialogButtons.MakeBarButton("Удалить строку");
            var btnGenerate = DialogButtons.MakeBarButton("Сформировать запрос");
            var btnArchive = DialogButtons.MakeBarButton("Архив");
            var btnClose = DialogButtons.MakeBarButton("Закрыть");
            btnRemove.Click += OnRemoveLine;
            btnGenerate.Click += OnGenerate;
            btnArchive.Click += OnArchive;
            btnClose.Click += (s, e) => Close();
            bottom.Controls.Add(btnRemove);
            bottom.Controls.Add(btnGenerate);
            bottom.Controls.Add(btnArchive);
            bottom.Controls.Add(btnClose);

            Controls.Add(_grid);
            Controls.Add(bottom);
            Controls.Add(entry);
            Controls.Add(top);

            ReloadCartridgeList();
            ReloadDraftGrid();
            DialogButtons.AttachAutoSizeOnShown(this);
            Shown += (s, e) => SyncToolbarRowHeights(btnFind, btnAddLine);
        }

        private static void AddEntryColumn(TableLayoutPanel entry, int column, string caption, Control input,
            int gapAfter = 10)
        {
            var side = new Padding(0, 0, gapAfter, 0);
            entry.Controls.Add(new Label
            {
                Text = caption,
                AutoSize = true,
                Margin = new Padding(side.Left, 0, side.Right, 4)
            }, column, 0);
            input.Margin = side;
            entry.Controls.Add(input, column, 1);
        }

        private static Label MakeFldLbl(string t, int topGap) => new Label
        {
            Text = t,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoSize = false,
            Margin = new Padding(0, topGap, 8, 0)
        };

        private void SyncToolbarRowHeights(Button btnFind, Button btnAddLine)
        {
            DialogButtons.RefreshAutoSizedButtons(this);
            SyncSearchRowHeight(btnFind);
            SyncEntryRowHeight(btnAddLine);
        }

        private void SyncSearchRowHeight(Button btnFind)
        {
            if (_searchRowHost == null || btnFind == null) return;
            const int searchGap = 14;
            var fieldH = Math.Max(_txtFio.PreferredHeight, _txtInv.PreferredHeight);
            var contentH = Math.Max(fieldH, btnFind.Height);
            var row1 = searchGap + contentH + 6;
            if (row1 < btnFind.Height + searchGap + 4)
                row1 = btnFind.Height + searchGap + 4;
            _searchRowHost.RowStyles[1] = new RowStyle(SizeType.Absolute, row1);
            _searchRowHost.PerformLayout();
        }

        private void SyncEntryRowHeight(Button btnAddLine)
        {
            if (_entryRowHost == null || btnAddLine == null) return;
            var inputH = Math.Max(_txtModel.PreferredHeight,
                Math.Max(_cmbCartridge.PreferredHeight,
                    Math.Max(_txtAnalog.PreferredHeight, _numQty.PreferredHeight)));
            var rowH = Math.Max(inputH, btnAddLine.Height) + 6;
            if (rowH < btnAddLine.Height + 4) rowH = btnAddLine.Height + 4;
            _entryRowHost.RowStyles[1] = new RowStyle(SizeType.Absolute, rowH);
            _entryRowHost.PerformLayout();
        }

        private void HookFindOnEnter(TextBox box)
        {
            box.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                OnFindPrinter(s, e);
            };
        }

        private void OnArchive(object sender, EventArgs e)
        {
            using (var dlg = new CartridgeRefillArchiveForm(_databasePath))
                dlg.ShowDialog(this);
        }

        private void LoadAddresses()
        {
            _cmbAddress.Items.Clear();
            using (var conn = DatabaseInitializer.Open(_databasePath))
            foreach (var a in ReferenceItemRepository.GetValues(conn, ReferenceListNames.Address))
                _cmbAddress.Items.Add(a);
        }

        private void SelectSavedAddress()
        {
            var saved = (_config.LastRefillAddress ?? "").Trim();
            if (saved.Length == 0 && _cmbAddress.Items.Count > 0)
            {
                _cmbAddress.SelectedIndex = 0;
                return;
            }

            for (var i = 0; i < _cmbAddress.Items.Count; i++)
                if (string.Equals(_cmbAddress.Items[i].ToString(), saved, StringComparison.OrdinalIgnoreCase))
                {
                    _cmbAddress.SelectedIndex = i;
                    return;
                }

            if (_cmbAddress.Items.Count > 0) _cmbAddress.SelectedIndex = 0;
        }

        private void SaveLastAddress()
        {
            if (_cmbAddress.SelectedItem == null) return;
            _config.LastRefillAddress = _cmbAddress.SelectedItem.ToString();
            try
            {
                _config.Save(_appDir);
            }
            catch
            {
                /* ignore */
            }
        }

        private string CurrentAddress() => _cmbAddress.SelectedItem as string ?? "";

        private void ReloadCartridgeList()
        {
            _cmbCartridge.Items.Clear();
            using (var conn = DatabaseInitializer.Open(_databasePath))
            foreach (var name in CartridgeCatalogRepository.DistinctCartridgeNames(conn))
                _cmbCartridge.Items.Add(name);
        }

        private void ApplyPrinterPick(PrinterPick pick)
        {
            if (pick == null) return;
            _txtInv.Text = pick.InventoryNumber;
            _txtModel.Text = pick.Model ?? "";
            if (string.IsNullOrWhiteSpace(_txtFio.Text))
                _txtFio.Text = pick.PersonFio ?? "";
            PickCartridgeForModel(pick.Model);
        }

        private void PickCartridgeForModel(string model)
        {
            using (var conn = DatabaseInitializer.Open(_databasePath))
            {
                var forModel = CartridgeCatalogRepository.ForPrinterModel(conn, model);
                if (forModel.Count > 0)
                {
                    SelectCartridgeInCombo(forModel[0].CartridgeName);
                    _txtAnalog.Text = forModel[0].CartridgeAnalog ?? "";
                    return;
                }
            }

            if (_cmbCartridge.Items.Count > 0)
            {
                _cmbCartridge.SelectedIndex = 0;
                SyncAnalogFromCartridge();
            }
        }

        private void SelectCartridgeInCombo(string name)
        {
            for (var i = 0; i < _cmbCartridge.Items.Count; i++)
                if (string.Equals(_cmbCartridge.Items[i].ToString(), name, StringComparison.OrdinalIgnoreCase))
                {
                    _cmbCartridge.SelectedIndex = i;
                    return;
                }
            if (name != null) _cmbCartridge.Items.Add(name);
            _cmbCartridge.SelectedItem = name;
        }

        private void SyncAnalogFromCartridge()
        {
            var name = _cmbCartridge.SelectedItem as string;
            if (string.IsNullOrWhiteSpace(name))
            {
                _txtAnalog.Text = "";
                return;
            }

            using (var conn = DatabaseInitializer.Open(_databasePath))
            {
                var row = CartridgeCatalogRepository.FindByCartridgeName(conn, name);
                _txtAnalog.Text = row?.CartridgeAnalog ?? "";
            }
        }

        private void OnFindPrinter(object sender, EventArgs e)
        {
            var inv = _txtInv.Text.Trim();
            var fio = _txtFio.Text.Trim();
            var addr = CurrentAddress();

            if (inv.Length > 0)
            {
                var one = PrinterLookupService.FindPrinterByInventory(_databasePath, inv);
                if (one != null)
                {
                    ApplyPrinterPick(one);
                    return;
                }

                MessageBox.Show(
                    "Принтер с таким инв. № не найден в учёте.\nВведите модель и картридж вручную.",
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (fio.Length == 0)
            {
                MessageBox.Show("Укажите ФИО или инв. №.", Text, MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            var list = PrinterLookupService.FindPrintersByFio(_databasePath, fio, addr);
            if (list.Count == 0)
            {
                MessageBox.Show("На АРМ не найдено принтеров/МФУ для указанных ФИО и адреса.", Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (list.Count == 1)
            {
                ApplyPrinterPick(list[0]);
                return;
            }

            using (var dlg = new PrinterPickForm(list))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                ApplyPrinterPick(dlg.Selected);
            }
        }

        private bool BlockWrite() => ReadOnlyDatabaseGuard.BlockIfReadOnly(this, _config);

        private void OnAddLine(object sender, EventArgs e)
        {
            if (BlockWrite()) return;
            var inv = _txtInv.Text.Trim();
            if (inv.Length == 0)
            {
                MessageBox.Show("Укажите инв. №.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var row = new CartridgeRefillDraftRow
            {
                Address = CurrentAddress(),
                Fio = _txtFio.Text.Trim(),
                PrinterInv = inv,
                PrinterModel = _txtModel.Text.Trim(),
                CartridgeName = _cmbCartridge.SelectedItem as string ?? "",
                CartridgeAnalog = _txtAnalog.Text.Trim(),
                Quantity = (int)_numQty.Value
            };

            using (var conn = DatabaseInitializer.Open(_databasePath))
                CartridgeRefillRepository.AddDraft(conn, row);
            ReloadDraftGrid();
        }

        private void ReloadDraftGrid()
        {
            using (var conn = DatabaseInitializer.Open(_databasePath))
            {
                var data = CartridgeRefillRepository.LoadDraft(conn);
                _grid.DataSource = BuildDraftTable(data);
            }
        }

        private static System.Data.DataTable BuildDraftTable(IList<CartridgeRefillDraftRow> rows)
        {
            var t = new System.Data.DataTable();
            t.Columns.Add("Id", typeof(int));
            t.Columns.Add("Инв. №", typeof(string));
            t.Columns.Add("Модель", typeof(string));
            t.Columns.Add("Картридж", typeof(string));
            t.Columns.Add("Аналог", typeof(string));
            t.Columns.Add("Кол-во", typeof(int));
            t.Columns.Add("ФИО", typeof(string));
            t.Columns["Id"].ColumnMapping = System.Data.MappingType.Hidden;
            foreach (var r in rows)
                t.Rows.Add(r.Id, r.PrinterInv, r.PrinterModel, r.CartridgeName, r.CartridgeAnalog, r.Quantity, r.Fio);
            return t;
        }

        private void OnRemoveLine(object sender, EventArgs e)
        {
            if (BlockWrite()) return;
            if (_grid.CurrentRow == null) return;
            var id = Convert.ToInt32(_grid.CurrentRow.Cells["Id"].Value);
            using (var conn = DatabaseInitializer.Open(_databasePath))
                CartridgeRefillRepository.DeleteDraft(conn, id);
            ReloadDraftGrid();
        }

        private void OnGenerate(object sender, EventArgs e)
        {
            if (BlockWrite()) return;
            IList<CartridgeRefillDraftRow> lines;
            using (var conn = DatabaseInitializer.Open(_databasePath))
                lines = CartridgeRefillRepository.LoadDraft(conn);
            if (lines.Count == 0)
            {
                MessageBox.Show("Список пуст — добавьте строки.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var text = CartridgeRefillRequestFormatter.BuildText(lines, out var total);
            SaveLastAddress();

            using (var conn = DatabaseInitializer.Open(_databasePath))
            {
                CartridgeRefillRepository.ArchiveRequest(conn, CurrentAddress(), text, total, lines);
                CartridgeRefillRepository.ClearDraft(conn);
            }

            ReloadDraftGrid();

            using (var preview = new CartridgeRefillResultForm(text))
                preview.ShowDialog(this);

            var save = MessageBox.Show("Сохранить запрос в текстовый файл?", Text, MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (save != DialogResult.Yes) return;
            using (var dlg = new SaveFileDialog
            {
                Filter = "Текст|*.txt",
                FileName = "заправка_картриджей_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm") + ".txt"
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                File.WriteAllText(dlg.FileName, text, new UTF8Encoding(true));
            }
        }
    }
}