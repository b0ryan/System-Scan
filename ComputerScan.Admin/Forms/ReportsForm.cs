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
            MinimumSize = new Size(560, 460);
            ClientSize = new Size(620, 500);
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

            var lblTpl = new Label
            {
                Text = "Шаблон отчёта:",
                Location = new Point(12, 14),
                AutoSize = true
            };
            _cmbTemplates = new ComboBox
            {
                Location = new Point(12, 34),
                Width = 580,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            foreach (var t in _templates)
                _cmbTemplates.Items.Add(t);
            if (_cmbTemplates.Items.Count > 0) _cmbTemplates.SelectedIndex = 0;
            _cmbTemplates.DisplayMember = "Title";
            _cmbTemplates.SelectedIndexChanged += (s, e) => UpdatePersonPanelVisibility();

            _pnlPerson = new Panel
            {
                Location = new Point(12, 66),
                Size = new Size(580, 56),
                Visible = false
            };
            var lblPerson = new Label { Text = "Сотрудник:", Location = new Point(0, 4), AutoSize = true };
            _cmbPerson = new ComboBox
            {
                Location = new Point(0, 24),
                Width = 580,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            _lblPersonHint = new Label
            {
                Text = "Сверху — только данные сотрудника; ПК и монитор — в строках техники (S/N, модель, разрешение).",
                Location = new Point(12, 124),
                Size = new Size(580, 32),
                Visible = false,
                ForeColor = SystemColors.GrayText
            };
            _pnlPerson.Controls.Add(lblPerson);
            _pnlPerson.Controls.Add(_cmbPerson);
            LoadPersonCombo();

            var btnTemplate = new Button
            {
                Text = "Выгрузить шаблон в Excel…",
                Location = new Point(12, 158),
                AutoSize = true
            };
            btnTemplate.Click += OnExportTemplate;

            var grp = new GroupBox
            {
                Text = "Свой запрос (только SELECT)",
                Location = new Point(12, 192),
                Size = new Size(580, 260),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom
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
            var pnlCustomBtn = new Panel { Dock = DockStyle.Bottom, Height = 40, Padding = new Padding(0, 8, 0, 0) };
            var btnCustom = new Button { Text = "Выгрузить свой SELECT в Excel…", AutoSize = true, Location = new Point(0, 6) };
            btnCustom.Click += OnExportCustom;
            pnlCustomBtn.Controls.Add(btnCustom);
            grp.Controls.Add(_txtCustomSql);
            grp.Controls.Add(pnlCustomBtn);

            var btnClose = new Button
            {
                Text = "Закрыть",
                DialogResult = DialogResult.Cancel,
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
                Location = new Point(512, 462),
                Size = new Size(80, 28)
            };

            Controls.Add(lblTpl);
            Controls.Add(_cmbTemplates);
            Controls.Add(_pnlPerson);
            Controls.Add(_lblPersonHint);
            Controls.Add(btnTemplate);
            Controls.Add(grp);
            Controls.Add(btnClose);
            CancelButton = btnClose;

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
            else
                ExportToExcel(tpl.Sql, tpl.Title, tpl);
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