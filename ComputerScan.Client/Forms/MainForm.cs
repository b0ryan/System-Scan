using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using ComputerScan.Client.Models;
using ComputerScan.Client.Services;

namespace ComputerScan.Client.Forms
{
    public sealed class MainForm : Form
    {
        private readonly string _appDir;
        private ReferenceBook _reference;
        private EnvConfig _env;

        private TextBox _txtFio;
        private TextBox _txtKabinet;
        private ComboBox _cmbAddress;
        private TextBox _txtVipPurpose;
        private Control _vipPurposeRowHost;
        private DataGridView _dgvArm;
        private DataGridViewComboBoxColumn _colType;

        private readonly Dictionary<string, TextBox> _autoFields = new Dictionary<string, TextBox>();
        private readonly Dictionary<string, Control> _autoLabels = new Dictionary<string, Control>();
        private static readonly string[] VipNetDetailKeys = { "VipNetNodeName", "VipNetNetworkId", "VipNetNodeId", "VipNetVersion" };

        private Button _btnCollect;
        private Button _btnSave;
        private ToolStripStatusLabel _status;
        private ClientHelpForm _helpForm;
        private DefaultPrinterSnapshot _lastPrinterSnapshot;

        private const int ArmGridRowHeight = 48;

        public MainForm()
        {
            _appDir = AppDomain.CurrentDomain.BaseDirectory;
            Text = "ComputerScan — сбор АРМ (тест)";
            AutoScaleMode = AutoScaleMode.Font;
            AutoScaleDimensions = new SizeF(96F, 96F);
            Font = new Font("Segoe UI", 9f);
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1024, 768);
            MinimumSize = new Size(960, 720);

            BuildUi();
            ReloadReferenceAndEnv();
            SeedDefaultArmRows();
            RunCollect(mergeManual: false);

            FormClosing += (s, e) => CloseHelpForm();
        }

        private void BuildUi()
        {
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5,
                Padding = new Padding(10)
            };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 300));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 52));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 48));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(root);

            root.Controls.Add(BuildEmployeeGroup(), 0, 0);
            root.Controls.Add(BuildArmGroup(), 0, 1);
            root.Controls.Add(BuildTechGroup(), 0, 2);
            root.Controls.Add(BuildProgramsGroup(), 0, 3);

            var bottom = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0)
            };
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var bottomLeft = new FlowLayoutPanel
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Margin = new Padding(0)
            };
            _btnCollect = new Button { Text = "Собрать заново", AutoSize = true, Margin = new Padding(0, 8, 8, 0) };
            _btnSave = new Button { Text = "Сохранить и выгрузить", AutoSize = true, Margin = new Padding(0, 8, 0, 0) };
            var btnHelp = new Button { Text = "Справка", AutoSize = true, Margin = new Padding(0, 8, 0, 0) };
            _btnCollect.Click += (s, e) => RunCollect(mergeManual: true);
            _btnSave.Click += (s, e) => SaveAndExport();
            btnHelp.Click += (s, e) => ShowOrActivateHelp();
            bottomLeft.Controls.Add(_btnCollect);
            bottomLeft.Controls.Add(_btnSave);
            bottom.Controls.Add(bottomLeft, 0, 0);
            bottom.Controls.Add(btnHelp, 1, 0);
            root.Controls.Add(bottom, 0, 4);

            var strip = new StatusStrip();
            _status = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
            strip.Items.Add(_status);
            Controls.Add(strip);
        }

        private GroupBox BuildEmployeeGroup()
        {
            var g = new GroupBox { Text = "Сотрудник", Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(10) };
            var t = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Top };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            _txtFio = AddRow(t, "ФИО *");
            _txtKabinet = AddRow(t, "Кабинет *");
            _cmbAddress = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 400, Anchor = AnchorStyles.Left | AnchorStyles.Right };
            t.Controls.Add(new Label { Text = "Адрес отделения *", AutoSize = true, Anchor = AnchorStyles.Left }, 0, t.RowCount);
            t.Controls.Add(_cmbAddress, 1, t.RowCount++);

            var vipRowIndex = t.RowCount++;
            _vipPurposeRowHost = new Panel { AutoSize = true, Visible = false };
            var vipInner = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Fill };
            vipInner.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160));
            vipInner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            vipInner.Controls.Add(new Label { Text = "Назначение ViPNet", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
            _txtVipPurpose = new TextBox { Anchor = AnchorStyles.Left | AnchorStyles.Right, Width = 400 };
            vipInner.Controls.Add(_txtVipPurpose, 1, 0);
            _vipPurposeRowHost.Controls.Add(vipInner);
            t.Controls.Add(_vipPurposeRowHost, 0, vipRowIndex);
            t.SetColumnSpan(_vipPurposeRowHost, 2);

            g.Controls.Add(t);
            return g;
        }

        private GroupBox BuildArmGroup()
        {
            var g = new GroupBox { Text = "Состав АРМ", Dock = DockStyle.Fill, Padding = new Padding(8) };
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
            var btnAdd = new Button { Text = "+ ещё единица", AutoSize = true };
            btnAdd.Click += (s, e) => AddArmRow(null, null, null, null);
            bar.Controls.Add(btnAdd);
            layout.Controls.Add(bar, 0, 0);

            _dgvArm = new DataGridView
            {
                Dock = DockStyle.Fill,
                AllowUserToAddRows = false,
                ColumnHeadersVisible = true,
                EnableHeadersVisualStyles = true,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false,
                MinimumSize = new Size(0, 200),
                RowTemplate = { Height = ArmGridRowHeight, MinimumHeight = ArmGridRowHeight }
            };
            _dgvArm.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                Padding = new Padding(4, 6, 4, 6),
                WrapMode = DataGridViewTriState.False
            };
            _dgvArm.DefaultCellStyle.Padding = new Padding(2, 4, 2, 4);
            _colType = new DataGridViewComboBoxColumn
            {
                Name = "colType",
                HeaderText = "Тип техники",
                FlatStyle = FlatStyle.Flat,
                DefaultCellStyle = { Padding = new Padding(1, 4, 1, 4) }
            };
            _dgvArm.Columns.Add(_colType);
            _dgvArm.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colInv",
                HeaderText = "Инв. № *",
                DefaultCellStyle = { Padding = new Padding(2, 4, 2, 4) }
            });
            _dgvArm.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colModel",
                HeaderText = "Модель",
                DefaultCellStyle = { Padding = new Padding(2, 4, 2, 4) }
            });
            _dgvArm.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colComment",
                HeaderText = "Комментарий",
                DefaultCellStyle = { Padding = new Padding(2, 4, 2, 4) }
            });
            var colDel = new DataGridViewButtonColumn
            {
                Name = "colDel",
                HeaderText = " ",
                Text = "убрать",
                UseColumnTextForButtonValue = true,
                FlatStyle = FlatStyle.Flat,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                Width = 84,
                DefaultCellStyle =
                {
                    Alignment = DataGridViewContentAlignment.MiddleCenter,
                    Padding = Padding.Empty
                }
            };
            _dgvArm.Columns.Add(colDel);
            _dgvArm.RowsAdded += (s, e) => NormalizeArmGridRowHeights();
            _dgvArm.CellContentClick += DgvArm_CellContentClick;
            _dgvArm.CellValueChanged += DgvArm_CellValueChanged;
            layout.Controls.Add(_dgvArm, 0, 1);
            g.Controls.Add(layout);
            return g;
        }

        private GroupBox BuildTechGroup()
        {
            var g = new GroupBox { Text = "Техника", Dock = DockStyle.Fill };
            var t = BuildFieldTable();
            AddAutoField(t, "Процессор", "Processor", readOnly: false);
            AddAutoField(t, "Объем ОЗУ", "RamTotal", readOnly: true);
            AddAutoField(t, "Тип и частота ОЗУ", "RamDetails", readOnly: true);
            AddAutoField(t, "Модель монитора", "Monitors", readOnly: false);
            AddAutoField(t, "Разрешение экрана", "ScreenResolution", readOnly: false);
            AddAutoField(t, "Модель МФУ / принтера", "PrintModel", readOnly: true);
            AddAutoField(t, "Тип подключения", "PrintConnection", readOnly: true);
            AddAutoField(t, "Имя ПК", "PcName", readOnly: true);
            AddAutoField(t, "Название ОС", "OsName", readOnly: true);
            AddAutoField(t, "Версия ОС", "OsVersion", readOnly: true);
            AddAutoField(t, "Разрядность", "Architecture", readOnly: true);
            AddAutoField(t, "Домен / Группа", "Domain", readOnly: true);
            AddAutoField(t, "Пользователь", "UserName", readOnly: true);
            AddAutoField(t, "Накопители", "Disks", readOnly: true);
            AddAutoField(t, "Видеокарта", "Gpu", readOnly: false);
            AddAutoField(t, "IP-адрес", "IpAddresses", readOnly: true);
            AddAutoField(t, "MAC-адрес", "MacAddresses", readOnly: true);
            AddAutoField(t, "DHCP", "Dhcp", readOnly: true);
            AddAutoField(t, "Дата сбора", "ScanDate", readOnly: true);
            g.Controls.Add(WrapScroll(t));
            return g;
        }

        private GroupBox BuildProgramsGroup()
        {
            var g = new GroupBox { Text = "Программы", Dock = DockStyle.Fill };
            var t = BuildFieldTable();
            AddAutoField(t, "ПО", "ProgramsSummary", readOnly: true);
            AddAutoField(t, "Node Name ViPNet", "VipNetNodeName", readOnly: false);
            AddAutoField(t, "Номер сети ViPNet", "VipNetNetworkId", readOnly: false);
            AddAutoField(t, "Node ID ViPNet", "VipNetNodeId", readOnly: false);
            AddAutoField(t, "Версия ViPNet", "VipNetVersion", readOnly: false);
            AddAutoField(t, "Версия Secret Net", "SecretNetVersion", readOnly: false);
            AddAutoField(t, "Версия КриптоПро CSP", "CryptoProVersion", readOnly: false);
            g.Controls.Add(WrapScroll(t));
            return g;
        }

        private static TableLayoutPanel BuildFieldTable()
        {
            var t = new TableLayoutPanel
            {
                ColumnCount = 2,
                AutoSize = true,
                Dock = DockStyle.Top,
                Padding = new Padding(4),
                AutoScroll = false
            };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 200));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            return t;
        }

        private static Panel WrapScroll(Control inner)
        {
            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            scroll.Controls.Add(inner);
            return scroll;
        }

        private TextBox AddRow(TableLayoutPanel t, string label)
        {
            var row = t.RowCount++;
            t.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
            var box = new TextBox { Anchor = AnchorStyles.Left | AnchorStyles.Right, Width = 400 };
            t.Controls.Add(box, 1, row);
            return box;
        }

        private void AddAutoField(TableLayoutPanel t, string label, string key, bool readOnly)
        {
            var row = t.RowCount++;
            var lbl = new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left };
            t.Controls.Add(lbl, 0, row);
            var box = new TextBox
            {
                Anchor = AnchorStyles.Left | AnchorStyles.Right,
                Width = 500,
                ReadOnly = readOnly,
                BackColor = readOnly ? SystemColors.Control : SystemColors.Window
            };
            t.Controls.Add(box, 1, row);
            _autoFields[key] = box;
            _autoLabels[key] = lbl;
        }

        private void SetFieldRowVisible(string key, bool visible)
        {
            if (_autoFields.ContainsKey(key))
            {
                _autoFields[key].Visible = visible;
                if (_autoLabels.ContainsKey(key)) _autoLabels[key].Visible = visible;
            }
        }

        private static bool IsVipNetInstalled(InventoryRecord r)
        {
            return !string.IsNullOrWhiteSpace(r.VipNetVersion) && r.VipNetVersion != "Не найдено";
        }

        private static string FormatProgramsSummary(InventoryRecord r)
        {
            var vip = IsVipNetInstalled(r) ? "Да" : "Нет";
            var secret = string.Equals(r.SecretNetInstalled, "Да", StringComparison.OrdinalIgnoreCase) ? "Да" : "Нет";
            var crypto = string.Equals(r.CryptoProInstalled, "Да", StringComparison.OrdinalIgnoreCase) ? "Да" : "Нет";
            return "ViPNet: " + vip + "  |  Secret Net: " + secret + "  |  КриптоПро: " + crypto;
        }

        private void UpdateVipNetUiState(InventoryRecord r)
        {
            var on = IsVipNetInstalled(r);
            if (_vipPurposeRowHost != null) _vipPurposeRowHost.Visible = on;
            if (!on) _txtVipPurpose.Text = "";
            foreach (var key in VipNetDetailKeys)
                SetFieldRowVisible(key, on);
        }

        private static string CombineMonitorsForCsv(string monitors, string resolution)
        {
            monitors = (monitors ?? "").Trim();
            resolution = (resolution ?? "").Trim();
            if (monitors.Length == 0) return resolution;
            if (resolution.Length == 0) return monitors;
            return monitors + " / " + resolution;
        }

        private static string YesNoFromVersion(string version)
        {
            return string.IsNullOrWhiteSpace(version) || version == "Не найдено" ? "Нет" : "Да";
        }

        private static bool IsUnavailableValue(string value)
        {
            return string.IsNullOrWhiteSpace(value)
                || string.Equals(value, "Не найдено", StringComparison.OrdinalIgnoreCase);
        }

        private static string PreferDetectedValue(string detected, string previous)
        {
            return IsUnavailableValue(detected) && !string.IsNullOrWhiteSpace(previous)
                ? previous
                : detected;
        }

        private void ReloadReferenceAndEnv()
        {
            _reference = ReferenceBookService.LoadFromAppDirectory(_appDir);
            _env = EnvConfig.Load(_appDir);

            _cmbAddress.Items.Clear();
            foreach (var a in _reference.Addresses)
                _cmbAddress.Items.Add(a);
            if (_cmbAddress.Items.Count > 0) _cmbAddress.SelectedIndex = 0;

            _colType.Items.Clear();
            foreach (var tp in _reference.EquipmentTypes)
                _colType.Items.Add(tp);

            var refName = string.IsNullOrEmpty(_reference.FilePath) ? "справочник не найден" : Path.GetFileName(_reference.FilePath);
            var smb = string.IsNullOrEmpty(_env.SmbPath) ? "(SMB не задан)" : _env.SmbPath;
            _status.Text = "Справочник: " + refName + " | Выгрузка: " + smb;
        }

        private void SeedDefaultArmRows()
        {
            _dgvArm.Rows.Clear();
            AddArmRow(PickType("Компьютер"), "", ModelPlaceholder, null);
            AddArmRow(PickType("Монитор"), "", ModelPlaceholder, null);
            AddArmRow(PickType("Принтер"), "", ModelPlaceholder, null);
        }

        private string PickType(string preferred)
        {
            if (_reference?.EquipmentTypes != null && _reference.EquipmentTypes.Contains(preferred))
                return preferred;
            if (_colType.Items.Count > 0) return _colType.Items[0].ToString();
            return preferred;
        }

        private void AddArmRow(string type, string inv, string model, string comment)
        {
            var i = _dgvArm.Rows.Add();
            var row = _dgvArm.Rows[i];
            row.Height = ArmGridRowHeight;
            if (!string.IsNullOrEmpty(type)) row.Cells["colType"].Value = type;
            row.Cells["colInv"].Value = inv ?? "";
            row.Cells["colModel"].Value = model ?? "";
            row.Cells["colComment"].Value = comment ?? "";
        }

        private void NormalizeArmGridRowHeights()
        {
            foreach (DataGridViewRow row in _dgvArm.Rows)
                row.Height = ArmGridRowHeight;
        }

        private void DgvArm_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            if (_dgvArm.Columns[e.ColumnIndex].Name != "colDel") return;
            _dgvArm.Rows.RemoveAt(e.RowIndex);
            SyncPrintModelFromArm();
        }

        private void DgvArm_CellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            var col = _dgvArm.Columns[e.ColumnIndex].Name;
            if (col != "colModel" && col != "colType") return;
            SyncPrintModelFromArm();
        }

        private void SyncPrintModelFromArm()
        {
            var row = FindPrintDeviceRow();
            if (row == null)
            {
                SetAuto("PrintModel", "");
                return;
            }

            var model = (row.Cells["colModel"].Value as string ?? "").Trim();
            if (model == ModelPlaceholder || model == "(железо ниже)") model = "";
            SetAuto("PrintModel", StripNetworkPrefix(model));
        }

        private void RunCollect(bool mergeManual)
        {
            var manual = mergeManual ? ReadRecordFromForm() : null;
            var collected = SystemCollector.Collect();
            if (mergeManual && manual != null)
            {
                if (!string.IsNullOrWhiteSpace(manual.Processor)) collected.Processor = manual.Processor;
                if (!string.IsNullOrWhiteSpace(manual.Gpu)) collected.Gpu = manual.Gpu;
                if (!string.IsNullOrWhiteSpace(manual.Monitors)) collected.Monitors = manual.Monitors;
                if (!string.IsNullOrWhiteSpace(manual.ScreenResolution)) collected.ScreenResolution = manual.ScreenResolution;
                collected.SecretNetVersion = PreferDetectedValue(collected.SecretNetVersion, manual.SecretNetVersion);
                collected.CryptoProVersion = PreferDetectedValue(collected.CryptoProVersion, manual.CryptoProVersion);
                collected.VipNetVersion = PreferDetectedValue(collected.VipNetVersion, manual.VipNetVersion);
                if (YesNoFromVersion(collected.SecretNetVersion) == "Да") collected.SecretNetInstalled = "Да";
                if (YesNoFromVersion(collected.CryptoProVersion) == "Да") collected.CryptoProInstalled = "Да";
                if (IsVipNetInstalled(collected))
                {
                    collected.VipNetPurpose = manual.VipNetPurpose;
                    collected.VipNetNetworkId = PreferDetectedValue(collected.VipNetNetworkId, manual.VipNetNetworkId);
                    collected.VipNetNodeId = PreferDetectedValue(collected.VipNetNodeId, manual.VipNetNodeId);
                    collected.VipNetNodeName = PreferDetectedValue(collected.VipNetNodeName, manual.VipNetNodeName);
                }
                else
                {
                    collected.VipNetPurpose = "";
                    collected.VipNetNetworkId = "";
                    collected.VipNetNodeId = "";
                    collected.VipNetNodeName = "";
                }
            }

            ApplyRecordToAutoFields(collected);
            HintMonitorModelFromWindows(collected.Monitors);
            _lastPrinterSnapshot = DefaultPrinterCollector.Collect();
            HintPrinterFromWindows(_lastPrinterSnapshot);
            UpdateVipNetUiState(collected);
            _status.Text = "Данные обновлены: " + DateTime.Now.ToString("HH:mm:ss");
        }

        private const string ModelPlaceholder = "(см. раздел «Техника»)";

        private void HintMonitorModelFromWindows(string monitorsText)
        {
            foreach (DataGridViewRow row in _dgvArm.Rows)
            {
                var tp = row.Cells["colType"].Value as string;
                if (tp == null) continue;
                var model = row.Cells["colModel"].Value as string ?? "";
                var isPlaceholder = string.IsNullOrWhiteSpace(model) || model == ModelPlaceholder
                    || model == "(железо ниже)";

                if (tp.IndexOf("компьютер", StringComparison.OrdinalIgnoreCase) >= 0 && isPlaceholder)
                    row.Cells["colModel"].Value = ModelPlaceholder;

                if (tp.IndexOf("монитор", StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (!isPlaceholder) continue;
                if (string.IsNullOrWhiteSpace(monitorsText))
                {
                    row.Cells["colModel"].Value = ModelPlaceholder;
                    continue;
                }
                if (monitorsText.IndexOf("Generic PnP", StringComparison.OrdinalIgnoreCase) >= 0
                    || monitorsText.Contains("S/N:1") || monitorsText.Contains("S/N: 1"))
                {
                    row.Cells["colModel"].Value = ModelPlaceholder;
                    continue;
                }
                row.Cells["colModel"].Value = monitorsText;
            }
        }

        private void HintPrinterFromWindows(DefaultPrinterSnapshot printer)
        {
            var printerRow = FindPrintDeviceRow();
            if (printerRow == null && printer != null && !printer.SkipAsShared &&
                !string.IsNullOrWhiteSpace(printer.ModelLabel))
            {
                AddArmRow(PickType(printer.EquipmentTypeName), "", ModelPlaceholder, null);
                printerRow = FindPrintDeviceRow();
            }

            if (printerRow == null)
            {
                SetPrintTechFields("", "");
                return;
            }

            var modelCell = printerRow.Cells["colModel"];
            var current = modelCell.Value as string ?? "";
            if (!IsAutoFillableModel(current))
            {
                ApplyPrinterRowStyle(printerRow, printer != null && printer.IsNetworkNotUsb);
                SetPrintTechFields(StripNetworkPrefix(current), printer == null ? "" : printer.ConnectionLabel);
                return;
            }

            ResetPrinterRowStyle(printerRow);

            if (printer == null || printer.SkipAsShared || string.IsNullOrWhiteSpace(printer.ModelLabel))
            {
                modelCell.Value = ModelPlaceholder;
                SetPrintTechFields("", "");
                if (printer != null && printer.SkipAsShared)
                    _status.Text = printer.SkipReason;
                return;
            }

            printerRow.Cells["colType"].Value = PickType(printer.EquipmentTypeName);
            modelCell.Value = printer.ModelLabel;
            ApplyPrinterRowStyle(printerRow, printer.IsNetworkNotUsb);
            SetPrintTechFields(printer.ModelLabel, printer.ConnectionLabel);
        }

        private DataGridViewRow FindPrintDeviceRow()
        {
            foreach (DataGridViewRow row in _dgvArm.Rows)
            {
                var tp = row.Cells["colType"].Value as string;
                if (IsPrintDeviceType(tp)) return row;
            }

            return null;
        }

        private static bool IsPrintDeviceType(string type)
        {
            if (string.IsNullOrEmpty(type)) return false;
            if (type.IndexOf("мфу", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return type.IndexOf("принтер", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void SetPrintTechFields(string model, string connection)
        {
            SetAuto("PrintModel", model);
            SetAuto("PrintConnection", connection);
        }

        private static string StripNetworkPrefix(string model)
        {
            const string prefix = "[сеть] ";
            if (model != null && model.StartsWith(prefix, StringComparison.Ordinal))
                return model.Substring(prefix.Length);
            return model ?? "";
        }

        private static bool IsAutoFillableModel(string model)
        {
            if (string.IsNullOrWhiteSpace(model)) return true;
            if (model == ModelPlaceholder || model == "(железо ниже)") return true;
            if (model.StartsWith("[сеть] ", StringComparison.Ordinal)) return true;
            return false;
        }

        private static void ApplyPrinterRowStyle(DataGridViewRow row, bool network)
        {
            if (network)
            {
                row.Cells["colModel"].Style.ForeColor = Color.FromArgb(153, 61, 0);
                row.Cells["colModel"].Style.BackColor = Color.FromArgb(255, 244, 208);
            }
            else
                ResetPrinterRowStyle(row);
        }

        private static void ResetPrinterRowStyle(DataGridViewRow row)
        {
            row.Cells["colModel"].Style.ForeColor = SystemColors.ControlText;
            row.Cells["colModel"].Style.BackColor = SystemColors.Window;
        }

        private void ApplyRecordToAutoFields(InventoryRecord r)
        {
            SetAuto("PcName", r.PcName);
            SetAuto("OsName", r.OsName);
            SetAuto("OsVersion", r.OsVersion);
            SetAuto("Architecture", r.Architecture);
            SetAuto("RamTotal", r.RamTotal);
            SetAuto("RamDetails", r.RamDetails);
            SetAuto("Domain", r.Domain);
            SetAuto("UserName", r.UserName);
            SetAuto("Processor", r.Processor);
            SetAuto("Disks", r.Disks);
            SetAuto("Gpu", r.Gpu);
            SetAuto("Monitors", r.Monitors);
            SetAuto("ScreenResolution", r.ScreenResolution);
            SetAuto("PrintModel", r.PrinterModel);
            SetAuto("PrintConnection", r.PrinterConnection);
            SetAuto("ProgramsSummary", FormatProgramsSummary(r));
            SetAuto("IpAddresses", r.IpAddresses);
            SetAuto("MacAddresses", r.MacAddresses);
            SetAuto("Dhcp", r.Dhcp);
            SetAuto("VipNetNetworkId", r.VipNetNetworkId);
            SetAuto("VipNetNodeId", r.VipNetNodeId);
            SetAuto("VipNetNodeName", r.VipNetNodeName);
            SetAuto("VipNetVersion", r.VipNetVersion);
            SetAuto("SecretNetVersion", r.SecretNetVersion);
            SetAuto("CryptoProVersion", r.CryptoProVersion);
            SetAuto("ScanDate", r.ScanDate);
        }

        private void SetAuto(string key, string value)
        {
            if (_autoFields.ContainsKey(key))
                _autoFields[key].Text = value ?? "";
        }

        private InventoryRecord ReadRecordFromForm()
        {
            var units = ReadArmUnits();
            SyncArmInventoryToGrid(units);
            var r = new InventoryRecord
            {
                Fio = _txtFio.Text.Trim(),
                Kabinet = _txtKabinet.Text.Trim(),
                Address = _cmbAddress.SelectedItem as string ?? "",
                VipNetPurpose = _txtVipPurpose.Text.Trim(),
                ArmComposition = ArmCompositionFormatter.Format(units),
                PcInventoryNumber = ArmInventoryHelper.FindInventoryForType(units, "компьютер"),
                MonitorInventoryNumber = ArmInventoryHelper.FindInventoryForType(units, "монитор"),
                PrinterInventoryNumber = ArmInventoryHelper.FindPrinterInventory(units),
                PrinterModel = _autoFields.ContainsKey("PrintModel") ? _autoFields["PrintModel"].Text : "",
                PrinterConnection = _autoFields.ContainsKey("PrintConnection") ? _autoFields["PrintConnection"].Text : "",
                PcName = _autoFields["PcName"].Text,
                OsName = _autoFields["OsName"].Text,
                OsVersion = _autoFields["OsVersion"].Text,
                Architecture = _autoFields["Architecture"].Text,
                RamTotal = _autoFields["RamTotal"].Text,
                RamDetails = _autoFields["RamDetails"].Text,
                Domain = _autoFields["Domain"].Text,
                UserName = _autoFields["UserName"].Text,
                Processor = _autoFields["Processor"].Text,
                Disks = _autoFields["Disks"].Text,
                Gpu = _autoFields["Gpu"].Text,
                Monitors = _autoFields["Monitors"].Text,
                ScreenResolution = _autoFields["ScreenResolution"].Text,
                IpAddresses = _autoFields["IpAddresses"].Text,
                MacAddresses = _autoFields["MacAddresses"].Text,
                Dhcp = _autoFields["Dhcp"].Text,
                VipNetNetworkId = _autoFields["VipNetNetworkId"].Text,
                VipNetNodeId = _autoFields["VipNetNodeId"].Text,
                VipNetNodeName = _autoFields["VipNetNodeName"].Text,
                VipNetVersion = _autoFields["VipNetVersion"].Text,
                SecretNetInstalled = YesNoFromVersion(_autoFields["SecretNetVersion"].Text),
                SecretNetVersion = _autoFields["SecretNetVersion"].Text,
                CryptoProInstalled = YesNoFromVersion(_autoFields["CryptoProVersion"].Text),
                CryptoProVersion = _autoFields["CryptoProVersion"].Text,
                ScanDate = string.IsNullOrWhiteSpace(_autoFields["ScanDate"].Text)
                    ? DateTime.Now.ToString("dd.MM.yyyy HH:mm")
                    : _autoFields["ScanDate"].Text
            };
            return r;
        }

        private void SyncArmInventoryToGrid(List<ArmUnit> units)
        {
            if (units == null) return;
            foreach (DataGridViewRow row in _dgvArm.Rows)
            {
                var tp = row.Cells["colType"].Value as string;
                if (string.IsNullOrWhiteSpace(tp)) continue;
                foreach (var u in units)
                {
                    if (!string.Equals(u.EquipmentType, tp, StringComparison.OrdinalIgnoreCase)) continue;
                    row.Cells["colInv"].Value = u.InventoryNumber;
                    break;
                }
            }
        }

        private List<ArmUnit> ReadArmUnits()
        {
            var list = new List<ArmUnit>();
            foreach (DataGridViewRow row in _dgvArm.Rows)
            {
                var tp = row.Cells["colType"].Value as string;
                if (string.IsNullOrWhiteSpace(tp)) continue;
                var model = (row.Cells["colModel"].Value as string ?? "").Trim();
                if (model == ModelPlaceholder || model == "(железо ниже)") model = "";
                list.Add(new ArmUnit
                {
                    EquipmentType = tp,
                    InventoryNumber = (row.Cells["colInv"].Value as string ?? "").Trim(),
                    Model = model,
                    Comment = (row.Cells["colComment"].Value as string ?? "").Trim()
                });
            }
            ArmInventoryHelper.ApplyStandardSuffixes(list);
            return list;
        }

        private bool ValidateForm(out string error)
        {
            if (string.IsNullOrWhiteSpace(_txtFio.Text)) { error = "Укажите ФИО"; return false; }
            if (string.IsNullOrWhiteSpace(_txtKabinet.Text)) { error = "Укажите кабинет"; return false; }
            if (_cmbAddress.SelectedItem == null) { error = "Выберите адрес отделения"; return false; }
            if (_vipPurposeRowHost != null && _vipPurposeRowHost.Visible && string.IsNullOrWhiteSpace(_txtVipPurpose.Text))
            {
                error = "Укажите назначение ViPNet";
                return false;
            }
            foreach (DataGridViewRow row in _dgvArm.Rows)
            {
                var tp = row.Cells["colType"].Value as string;
                var inv = row.Cells["colInv"].Value as string;
                if (string.IsNullOrWhiteSpace(tp)) continue;
                if (string.IsNullOrWhiteSpace(inv))
                {
                    error = "Для «" + tp + "» укажите инвентарный номер";
                    return false;
                }
            }
            error = null;
            return true;
        }

        private void SaveAndExport()
        {
            string err;
            if (!ValidateForm(out err))
            {
                MessageBox.Show(err, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var r = ReadRecordFromForm();
            r.Monitors = CombineMonitorsForCsv(r.Monitors, r.ScreenResolution);
            var localCsv = Path.Combine(_appDir, "inventory.csv");
            InventoryCsvWriter.AppendRow(localCsv, r);

            var csvLine = InventoryCsvWriter.BuildDataLine(r);

            var share = ShareExporter.TryAppendLine(_env.SmbPath, csvLine, null);
            if (share.Success)
            {
                _status.Text = share.Message;
                MessageBox.Show("Успех.\n" + share.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var fallback = Path.Combine(_appDir, InventoryCsvWriter.SafeFileNameFromFio(r.Fio) + ".csv");
            InventoryCsvWriter.AppendRow(fallback, r);
            _status.Text = "Share: " + share.Message + " | Локально: " + fallback;
            MessageBox.Show(
                "Не удалось записать на общую папку:\n" + share.Message + "\n\nСохранён резерв:\n" + fallback + "\n\nЛокальный журнал: " + localCsv,
                Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void ShowOrActivateHelp()
        {
            if (_helpForm != null && !_helpForm.IsDisposed)
            {
                if (_helpForm.WindowState == FormWindowState.Minimized)
                    _helpForm.WindowState = FormWindowState.Normal;
                _helpForm.Activate();
                return;
            }

            _helpForm = new ClientHelpForm(_appDir);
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

    }
}