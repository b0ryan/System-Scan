using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using ComputerScan.Admin.Models;
using ComputerScan.Admin.Services;

namespace ComputerScan.Admin.Forms
{
    public sealed class ReportsForm : Form
    {
        private readonly string _databasePath;
        private readonly string _appDir;
        private readonly ComboBox _cmbTemplates;
        private readonly ComboBox _cmbPerson;
        private readonly Panel _pnlPerson;
        private readonly Label _lblPersonHint;
        private readonly TextBox _txtCustomSql;
        private ReportTemplate[] _templates;

        public ReportsForm(string databasePath, string appDir)
        {
            _databasePath = databasePath;
            _appDir = appDir;

            Text = "Отчёты";
            MinimumSize = new Size(560, 480);
            ClientSize = new Size(620, 520);
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Segoe UI", 9f);
            AutoScaleMode = AutoScaleMode.Font;
            AutoScaleDimensions = new SizeF(96F, 96F);

            try
            {
                _templates = new System.Collections.Generic.List<ReportTemplate>(ReportTemplateLoader.Load(appDir))
                    .ToArray();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _templates = new ReportTemplate[0];
            }

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 7,
                Padding = new Padding(12)
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var lblTpl = new Label
            {
                Text = "Шаблон отчёта:",
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 4)
            };
            _cmbTemplates = new ComboBox
            {
                Dock = DockStyle.Top,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Margin = new Padding(0, 0, 0, 8)
            };
            foreach (var t in _templates)
                _cmbTemplates.Items.Add(t);
            if (_cmbTemplates.Items.Count > 0) _cmbTemplates.SelectedIndex = 0;
            _cmbTemplates.DisplayMember = "Title";
            _cmbTemplates.SelectedIndexChanged += (s, e) => UpdatePersonPanelVisibility();

            _pnlPerson = new Panel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Top,
                Margin = new Padding(0, 0, 0, 4),
                Visible = false
            };
            var lblPerson = new Label { Text = "Сотрудник:", AutoSize = true, Dock = DockStyle.Top, Margin = new Padding(0, 0, 0, 4) };
            _cmbPerson = new ComboBox
            {
                Dock = DockStyle.Top,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Margin = new Padding(0, 0, 0, 0)
            };
            _pnlPerson.Controls.Add(_cmbPerson);
            _pnlPerson.Controls.Add(lblPerson);
            LoadPersonCombo();

            _lblPersonHint = new Label
            {
                Text = "Сверху — только данные сотрудника; ПК и монитор — в строках техники (S/N, модель, разрешение).",
                AutoSize = true,
                Dock = DockStyle.Top,
                Visible = false,
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(0, 0, 0, 8)
            };
            root.Controls.Add(lblTpl, 0, 0);
            root.Controls.Add(_cmbTemplates, 0, 1);
            root.Controls.Add(_pnlPerson, 0, 2);
            root.Controls.Add(_lblPersonHint, 0, 3);

            var btnTemplate = DialogButtons.MakeBarButton("Выгрузить шаблон в Excel");
            btnTemplate.Margin = new Padding(0, 0, 0, 10);
            btnTemplate.Click += OnExportTemplate;
            root.Controls.Add(btnTemplate, 0, 4);

            var grp = new GroupBox
            {
                Text = "Свой запрос (только SELECT)",
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 0, 8)
            };
            _txtCustomSql = new TextBox
            {
                Multiline = true,
                ScrollBars = ScrollBars.Both,
                WordWrap = false,
                Dock = DockStyle.Fill,
                Font = new Font("Consolas", 9f),
                Text =
                    "SELECT p.Fio AS \"ФИО\", p.Kabinet AS \"Кабинет\"\r\nFROM Person p\r\nORDER BY p.Fio\r\nLIMIT 100"
            };
            var pnlCustomBtn = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(0, 8, 0, 0)
            };
            var btnCustom = DialogButtons.MakeBarButton("Выгрузить свой SELECT в Excel");
            btnCustom.Click += OnExportCustom;
            pnlCustomBtn.Controls.Add(btnCustom);
            grp.Controls.Add(_txtCustomSql);
            grp.Controls.Add(pnlCustomBtn);
            root.Controls.Add(grp, 0, 5);

            var footer = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                Margin = new Padding(0, 4, 0, 0)
            };
            var btnClose = DialogButtons.MakeBarButton("Закрыть");
            btnClose.DialogResult = DialogResult.Cancel;
            btnClose.Margin = new Padding(0);
            footer.Controls.Add(btnClose);
            root.Controls.Add(footer, 0, 6);

            Controls.Add(root);
            CancelButton = btnClose;

            DialogButtons.AttachAutoSizeOnShown(this);
            UpdatePersonPanelVisibility();
        }

        private void LoadPersonCombo()
        {
            _cmbPerson.Items.Clear();
            _cmbPerson.Items.Add(new PersonChoice(null, "— Все сотрудники (отдельный блок на каждого) —"));
            try
            {
                foreach (var p in PersonListQuery.ListAll(_databasePath))
                    _cmbPerson.Items.Add(new PersonChoice(p.Id, p.Fio));
            }
            catch
            {
                /* empty db */
            }
            if (_cmbPerson.Items.Count > 0) _cmbPerson.SelectedIndex = 0;
            _cmbPerson.DisplayMember = "Display";
        }

        private void UpdatePersonPanelVisibility()
        {
            var tpl = _cmbTemplates.SelectedItem as ReportTemplate;
            var show = tpl != null && tpl.IsPersonFullHandler;
            _pnlPerson.Visible = show;
            _lblPersonHint.Visible = show;
        }

        private void OnExportTemplate(object sender, EventArgs e)
        {
            var tpl = _cmbTemplates.SelectedItem as ReportTemplate;
            if (tpl == null)
            {
                MessageBox.Show("Выберите шаблон.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (tpl.IsPersonFullHandler)
                ExportPersonFull(tpl);
            else if (tpl.IsEquipmentFullHandler)
                ExportEquipmentFull(tpl);
            else if (tpl.IsOutOfArmImportTemplateHandler)
                ExportOutOfArmImportTemplate(tpl);
            else
                ExportToExcel(tpl.Sql, tpl.Title, tpl);
        }

        private void ExportOutOfArmImportTemplate(ReportTemplate tpl)
        {
            using (var dlg = new SaveFileDialog
            {
                Filter = "Excel|*.xlsx",
                FileName = SanitizeFileName(tpl.Title) + ".xlsx",
                Title = "Сохранить бланк для импорта"
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    OutOfArmXlsxTemplateExporter.Export(_databasePath, dlg.FileName);
                    MessageBox.Show(
                        "Сохранён бланк:\n" + dlg.FileName +
                        "\n\nЗаполните строки на листе «" + OutOfArmXlsxColumns.SheetImportName +
                        "» и загрузите файл через «Импорт».",
                        Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void ExportEquipmentFull(ReportTemplate tpl)
        {
            using (var dlg = new SaveFileDialog
            {
                Filter = "Excel|*.xlsx",
                FileName = SanitizeFileName(tpl.Title) + "_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm") + ".xlsx",
                Title = "Сохранить отчёт"
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    var count = EquipmentFullXlsxExporter.Export(_databasePath, dlg.FileName);
                    MessageBox.Show("Сохранено:\n" + dlg.FileName + "\n\nСтрок техники: " + count, Text,
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void ExportPersonFull(ReportTemplate tpl)
        {
            var choice = _cmbPerson.SelectedItem as PersonChoice;
            if (_cmbPerson.Visible && choice == null)
            {
                MessageBox.Show("Выберите сотрудника или «Все сотрудники».", Text, MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            var suffix = choice?.Id == null ? "все" : SanitizeFileName(choice.Display);
            using (var dlg = new SaveFileDialog
            {
                Filter = "Excel|*.xlsx",
                FileName = SanitizeFileName(tpl.Title) + "_" + suffix + "_" +
                           DateTime.Now.ToString("yyyy-MM-dd_HH-mm") + ".xlsx",
                Title = "Сохранить отчёт"
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    var count = PersonFullXlsxExporter.Export(_databasePath, choice?.Id, dlg.FileName);
                    MessageBox.Show("Сохранено:\n" + dlg.FileName + "\n\nСотрудников в файле: " + count, Text,
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void OnExportCustom(object sender, EventArgs e)
        {
            ExportToExcel(_txtCustomSql.Text, "Свой_отчёт", null);
        }

        private void ExportToExcel(string sql, string suggestedName, ReportTemplate template)
        {
            try
            {
                var table = ReportQueryRunner.RunSelect(_databasePath, sql);
                if (table.Rows.Count == 0)
                {
                    if (MessageBox.Show("Запрос не вернул строк. Всё равно сохранить пустой файл?",
                            Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                        return;
                }

                using (var dlg = new SaveFileDialog
                {
                    Filter = "Excel|*.xlsx",
                    FileName = SanitizeFileName(suggestedName) + "_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm") + ".xlsx",
                    Title = "Сохранить отчёт"
                })
                {
                    if (dlg.ShowDialog(this) != DialogResult.OK) return;
                    ReportXlsxExporter.Export(table, dlg.FileName, suggestedName, template);
                    MessageBox.Show("Сохранено:\n" + dlg.FileName + "\n\nСтрок: " + table.Rows.Count, Text,
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private static string SanitizeFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "report";
            foreach (var c in Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            return name.Trim();
        }

        private sealed class PersonChoice
        {
            public int? Id { get; }
            public string Display { get; }

            public PersonChoice(int? id, string display)
            {
                Id = id;
                Display = display;
            }
        }
    }
}