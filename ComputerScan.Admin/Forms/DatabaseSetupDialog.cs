using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Ookii.Dialogs.WinForms;

namespace ComputerScan.Admin.Forms
{
    public sealed class DatabaseSetupDialog : Form
    {
        private readonly TextBox _txtDatabase;
        private readonly RadioButton _rbExisting;
        private readonly RadioButton _rbCreate;

        public string DatabasePath => _txtDatabase.Text.Trim();

        public DatabaseSetupDialog(string appDir)
        {
            Text = "Выбор базы данных ComputerScan";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(620, 330);
            ClientSize = new Size(620, 330);
            Font = new Font("Segoe UI", 9f);
            Padding = new Padding(14);

            var hint = new Label
            {
                Text = "База данных не выбрана или файл не найден. Выберите существующий файл или папку для создания новой базы.",
                Dock = DockStyle.Top,
                Height = 48,
                MaximumSize = new Size(590, 48)
            };

            var rbPanel = new Panel { Dock = DockStyle.Top, Height = 72 };
            _rbExisting = new RadioButton
            {
                Text = "Выбрать существующую базу данных (*.db)",
                AutoSize = true,
                Location = new Point(4, 8),
                Checked = true
            };
            _rbCreate = new RadioButton
            {
                Text = "Создать новую базу в выбранной папке (inventory.db)",
                AutoSize = true,
                Location = new Point(4, 38)
            };
            rbPanel.Controls.Add(_rbExisting);
            rbPanel.Controls.Add(_rbCreate);

            var pathPanel = new Panel { Dock = DockStyle.Top, Height = 54 };
            var lbl = new Label
            {
                Text = "Файл базы:",
                AutoSize = true,
                Location = new Point(4, 4)
            };
            _txtDatabase = new TextBox
            {
                Location = new Point(4, 25),
                Width = 470,
                ReadOnly = true
            };
            var browse = DialogButtons.MakeDialogButton("Выбрать");
            browse.Location = new Point(478, 20);
            browse.Size = new Size(122, 36);
            browse.MinimumSize = new Size(122, 36);
            browse.Text = "Выбрать";
            browse.TextAlign = ContentAlignment.MiddleCenter;
            browse.Click += BrowseDatabase;
            pathPanel.Controls.Add(lbl);
            pathPanel.Controls.Add(_txtDatabase);
            pathPanel.Controls.Add(browse);

            var footer = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 56
            };
            var cancel = DialogButtons.MakeDialogButton("Отмена", DialogResult.Cancel);
            cancel.Text = "Отмена";
            cancel.Size = new Size(112, 36);
            cancel.MinimumSize = new Size(112, 36);
            cancel.TextAlign = ContentAlignment.MiddleCenter;

            var ok = DialogButtons.MakeDialogButton("ОК", DialogResult.OK);
            ok.Text = "ОК";
            ok.Size = new Size(112, 36);
            ok.MinimumSize = new Size(112, 36);
            ok.TextAlign = ContentAlignment.MiddleCenter;
            ok.Click += OkClick;

            footer.Resize += (s, e) =>
            {
                cancel.Location = new Point(Math.Max(0, footer.ClientSize.Width - 232), 10);
                ok.Location = new Point(Math.Max(0, footer.ClientSize.Width - 112), 10);
            };

            footer.Controls.Add(cancel);
            footer.Controls.Add(ok);

            Controls.Add(footer);
            Controls.Add(pathPanel);
            Controls.Add(rbPanel);
            Controls.Add(hint);
            AcceptButton = ok;
            CancelButton = cancel;
        }

        private void BrowseDatabase(object sender, EventArgs e)
        {
            if (_rbExisting.Checked)
            {
                using (var dlg = new OpenFileDialog
                {
                    Title = "Выберите файл базы данных ComputerScan",
                    Filter = "База SQLite (*.db)|*.db|Все файлы (*.*)|*.*",
                    CheckFileExists = true
                })
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                        _txtDatabase.Text = dlg.FileName;
                }
            }
            else
            {
                using (var dlg = new VistaFolderBrowserDialog
                {
                    Description = "Выберите папку для новой базы inventory.db",
                    UseDescriptionForTitle = true,
                    ShowNewFolderButton = true
                })
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                        _txtDatabase.Text = Path.Combine(dlg.SelectedPath, "inventory.db");
                }
            }
        }

        private void OkClick(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_txtDatabase.Text))
            {
                MessageBox.Show(
                    _rbExisting.Checked
                        ? "Выберите существующий файл базы данных."
                        : "Выберите папку для новой базы данных.",
                    Text,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                DialogResult = DialogResult.None;
                return;
            }

            if (_rbExisting.Checked && !File.Exists(_txtDatabase.Text))
            {
                MessageBox.Show("Выбранный файл базы данных не найден.", Text,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                DialogResult = DialogResult.None;
                return;
            }

            if (_rbCreate.Checked)
            {
                try
                {
                    var dir = Path.GetDirectoryName(_txtDatabase.Text);
                    if (!string.IsNullOrEmpty(dir))
                        Directory.CreateDirectory(dir);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Не удалось создать папку базы данных:\n" + ex.Message,
                        Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    DialogResult = DialogResult.None;
                }
            }
        }
    }
}
