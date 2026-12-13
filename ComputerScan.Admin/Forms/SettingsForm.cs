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
        private readonly AdminConfig _loaded;
        private readonly TextBox _txtDb;
        private readonly TextBox _txtClientExe;
        private readonly TextBox _txtRefExport;
        private readonly TextBox _txtSmb;

        public SettingsForm(AdminConfig config, string appDir, bool firstRun)
        {
            _appDir = appDir;
            _loaded = config;
            Text = "Настройки приложения администратора";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(540, 0);
            ClientSize = new Size(540, firstRun ? 440 : 400);
            Font = new Font("Segoe UI", 9f);
            AutoScaleMode = AutoScaleMode.Font;
            AutoScaleDimensions = new SizeF(96F, 96F);
            Padding = new Padding(12);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                ColumnCount = 1,
                RowCount = firstRun ? 5 : 4,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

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
                layout.Controls.Add(hint, 0, row++);
            }

            var dbDisplay = config.ReadOnlyDatabaseSnapshot
                ? config.NominalDatabasePath
                : config.DatabasePath;
            _txtDb = AddFieldRow(this, layout, row++, "База SQLite:",
                DatabaseExclusiveSession.PathForSettings(dbDisplay), out var btnDb);
            btnDb.Click += (s, e) => BrowseDatabase(_txtDb);

            _txtClientExe = AddFieldRow(this, layout, row++, "Клиент (.exe):", config.ClientExePath, out var btnExe);
            btnExe.Click += (s, e) => BrowseFile(_txtClientExe, "Exe|*.exe", save: false);

            _txtRefExport = AddFieldRow(this, layout, row++, "Папка справочника:", config.ReferenceExportFolder, out var btnRef);
            btnRef.Click += (s, e) => BrowseFolder(_txtRefExport);

            _txtSmb = AddFieldRow(this, layout, row, "SMB по умолчанию:", config.DefaultSmbPath, out var btnSmb);
            btnSmb.Click += (s, e) => BrowseSmbFolder();

            Controls.Add(layout);

            var buttons = new Panel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(0, 10, 0, 4)
            };
            var cancel = DialogButtons.MakeDialogButton("Отмена", DialogResult.Cancel);
            var ok = DialogButtons.MakeDialogButton("OK", DialogResult.OK);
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
            buttons.Controls.Add(DialogButtons.MakeDialogButtonBar(cancel, ok));
            Controls.Add(buttons);
            DialogButtons.AttachAutoSizeOnShown(this);
            Shown += (_, __) => FitHeightToContent(layout, buttons);
        }

        private void FitHeightToContent(Control content, Control footer)
        {
            content.PerformLayout();
            footer.PerformLayout();
            var need = content.PreferredSize.Height + footer.Height + footer.Margin.Vertical + Padding.Vertical + 8;
            if (ClientSize.Height < need)
                ClientSize = new Size(ClientSize.Width, need);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (DialogResult == DialogResult.OK)
            {
                var dbText = _txtDb.Text.Trim();
                if (Directory.Exists(dbText))
                    dbText = Path.Combine(dbText, "inventory.db");

                var cfg = new AdminConfig
                {
                    DatabasePath = DatabaseExclusiveSession.ToNominalPath(dbText),
                    ClientExePath = _txtClientExe.Text.Trim(),
                    ReferenceExportFolder = _txtRefExport.Text.Trim(),
                    DefaultSmbPath = _txtSmb.Text.Trim(),
                    LastRefillAddress = _loaded?.LastRefillAddress
                };
                cfg.Save(_appDir);
            }
            base.OnFormClosing(e);
        }

        private static TextBox AddFieldRow(Form owner, TableLayoutPanel layout, int row, string caption, string value,
            out Button browse)
        {
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var block = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                Margin = new Padding(0, 0, 0, 8)
            };
            block.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            block.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            block.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            block.RowStyles.Add(new RowStyle(SizeType.Absolute, 32f));

            var lbl = new Label
            {
                Text = caption,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 4)
            };
            block.SetColumnSpan(lbl, 2);
            block.Controls.Add(lbl, 0, 0);

            var box = new TextBox
            {
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top,
                Text = value ?? "",
                Margin = new Padding(0, 0, 6, 0)
            };
            browse = DialogButtons.MakeBarButton("Обзор");
            browse.Margin = new Padding(0, 0, 0, 0);
            browse.Anchor = AnchorStyles.Left | AnchorStyles.Top;

            block.Controls.Add(box, 0, 1);
            block.Controls.Add(browse, 1, 1);
            DialogButtons.RegisterBrowseRow(owner, block, 1, box, browse);
            layout.Controls.Add(block, 0, row);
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

        private void BrowseDatabase(TextBox target)
        {
            using (var menu = new ContextMenuStrip())
            {
                var existing = new ToolStripMenuItem("Выбрать существующий файл *.db");
                existing.Click += (s, e) =>
                {
                    using (var dlg = new OpenFileDialog
                    {
                        Title = "Выберите файл базы данных ComputerScan",
                        Filter = "База SQLite (*.db)|*.db|Все файлы (*.*)|*.*",
                        CheckFileExists = true
                    })
                    {
                        if (dlg.ShowDialog(this) == DialogResult.OK)
                            target.Text = dlg.FileName;
                    }
                };

                var create = new ToolStripMenuItem("Создать базу в выбранной папке (inventory.db)");
                create.Click += (s, e) =>
                {
                    if (FolderPicker.TryPick(this,
                            "Выберите папку для новой базы inventory.db",
                            target.Text,
                            allowNewFolder: true,
                            out var folder))
                    {
                        target.Text = Path.Combine(folder, "inventory.db");
                    }
                };

                menu.Items.Add(existing);
                menu.Items.Add(create);
                menu.Show(Cursor.Position);
            }
        }
    }
}