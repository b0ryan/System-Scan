using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using ComputerScan.Admin.Services;

namespace ComputerScan.Admin.Forms
{
    public sealed class SettingsForm : Form
    {
        private readonly string _appDir;
        private readonly TextBox _txtDb;
        private readonly TextBox _txtClientExe;
        private readonly TextBox _txtRefExport;
        private readonly TextBox _txtSmb;

        public SettingsForm(AdminConfig config, string appDir, bool firstRun)
        {
            _appDir = appDir;
            Text = "Настройки админки";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(540, firstRun ? 360 : 330);
            Font = new Font("Segoe UI", 9f);
            AutoScaleMode = AutoScaleMode.Font;
            AutoScaleDimensions = new SizeF(96F, 96F);
            Padding = new Padding(12);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                ColumnCount = 2,
                RowCount = firstRun ? 5 : 4,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 40f));

            var row = 0;
            if (firstRun)
            {
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                var hint = new Label
                {
                    Text = "Укажите путь к базе inventory.db (локальный диск).",
                    AutoSize = true,
                    MaximumSize = new Size(500, 0),
                    Margin = new Padding(0, 0, 0, 8)
                };
                layout.SetColumnSpan(hint, 2);
                layout.Controls.Add(hint, 0, row++);
            }

            _txtDb = AddFieldRow(layout, row++, "База SQLite:",
                DatabaseExclusiveSession.PathForSettings(config.DatabasePath), out var btnDb);
            btnDb.Click += (s, e) => BrowseFile(_txtDb, "SQLite|*.db|Все|*.*", save: true);

            _txtClientExe = AddFieldRow(layout, row++, "Клиент (.exe):", config.ClientExePath, out var btnExe);
            btnExe.Click += (s, e) => BrowseFile(_txtClientExe, "Exe|*.exe", save: false);

            _txtRefExport = AddFieldRow(layout, row++, "Папка справочника:", config.ReferenceExportFolder, out var btnRef);
            btnRef.Click += (s, e) => BrowseFolder(_txtRefExport);

            _txtSmb = AddFieldRow(layout, row, "SMB по умолчанию:", config.DefaultSmbPath, out var btnSmb);
            btnSmb.Click += (s, e) => BrowseSmbFolder();

            Controls.Add(layout);

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                FlowDirection = FlowDirection.RightToLeft,
                Height = 44,
                Padding = new Padding(0, 8, 0, 0)
            };
            var cancel = new Button { Text = "Отмена", DialogResult = DialogResult.Cancel, Size = new Size(85, 28) };
            var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Size = new Size(85, 28) };
            ok.Click += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(_txtDb.Text))
                {
                    MessageBox.Show("Укажите путь к базе данных.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    DialogResult = DialogResult.None;
                }
            };
            AcceptButton = ok;
            CancelButton = cancel;
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(ok);
            Controls.Add(buttons);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (DialogResult == DialogResult.OK)
            {
                var cfg = new AdminConfig
                {
                    DatabasePath = DatabaseExclusiveSession.ToNominalPath(_txtDb.Text.Trim()),
                    ClientExePath = _txtClientExe.Text.Trim(),
                    ReferenceExportFolder = _txtRefExport.Text.Trim(),
                    DefaultSmbPath = _txtSmb.Text.Trim()
                };
                cfg.Save(_appDir);
            }
            base.OnFormClosing(e);
        }

        private static TextBox AddFieldRow(TableLayoutPanel layout, int row, string caption, string value,
            out Button browse)
        {
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58f));

            var field = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 4, 6) };
            var lbl = new Label
            {
                Text = caption,
                Dock = DockStyle.Top,
                Height = 20,
                TextAlign = ContentAlignment.BottomLeft
            };
            var box = new TextBox { Dock = DockStyle.Top, Text = value ?? "" };
            field.Controls.Add(box);
            field.Controls.Add(lbl);

            browse = new Button
            {
                Text = "…",
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 22, 0, 6)
            };

            layout.Controls.Add(field, 0, row);
            layout.Controls.Add(browse, 1, row);
            return box;
        }

        private static void BrowseFile(TextBox target, string filter, bool save)
        {
            if (save)
            {
                using (var dlg = new SaveFileDialog { Filter = filter, FileName = Path.GetFileName(target.Text) })
                {
                    if (dlg.ShowDialog() == DialogResult.OK) target.Text = dlg.FileName;
                }
            }
            else
            {
                using (var dlg = new OpenFileDialog { Filter = filter })
                {
                    if (dlg.ShowDialog() == DialogResult.OK) target.Text = dlg.FileName;
                }
            }
        }

        private void BrowseFolder(TextBox target)
        {
            if (FolderPicker.TryPick(this, "Выберите папку", target.Text, allowNewFolder: true, out var path))
                target.Text = path;
        }

        private void BrowseSmbFolder()
        {
            if (FolderPicker.TryPick(this,
                    "Каталог, куда клиент пишет inventory.csv (сетевая или локальная папка)",
                    _txtSmb.Text, allowNewFolder: false, out var path))
                _txtSmb.Text = path;
        }
    }
}