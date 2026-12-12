using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using ComputerScan.Admin.Services;

namespace ComputerScan.Admin.Forms
{
    public sealed class ClientKitForm : Form
    {
        private readonly AdminConfig _config;
        private readonly string _appDir;
        private readonly TextBox _txtFolder;
        private readonly TextBox _txtSmb;
        private readonly TextBox _txtUser;
        private readonly TextBox _txtPass;
        private readonly TextBox _txtHost;
        private readonly TextBox _txtPort;

        public ClientKitForm(AdminConfig config, string appDir)
        {
            _config = config;
            _appDir = appDir;
            Text = "Собрать приложение сотрудника";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            MinimumSize = new Size(520, 480);
            ClientSize = new Size(560, 520);
            Font = new Font("Segoe UI", 9f);
            AutoScaleMode = AutoScaleMode.Font;
            AutoScaleDimensions = new SizeF(96F, 96F);

            var buttons = new Panel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(12, 10, 12, 12)
            };
            var cancel = DialogButtons.MakeDialogButton("Отмена", DialogResult.Cancel);
            var ok = DialogButtons.MakeDialogButton("Собрать");
            ok.Click += OnAssemble;
            buttons.Controls.Add(DialogButtons.MakeDialogButtonBar(cancel, ok));

            var scroll = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Padding = new Padding(12, 12, 12, 4)
            };

            var stack = new TableLayoutPanel
            {
                ColumnCount = 1,
                AutoSize = true,
                Dock = DockStyle.Top,
                Width = 520
            };
            stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            _txtFolder = AddPathRow(stack, 0, "Родительская папка:",
                "Выберите папку, внутри неё будет создана подпапка ComputerScan_…", "", allowNewFolder: true);
            _txtSmb = AddPathRow(stack, 1, "SMB_PATH (каталог на сервере):",
                "Выберите сетевую или локальную папку, куда клиент пишет inventory.csv",
                config.DefaultSmbPath ?? "", allowNewFolder: false);
            _txtUser = AddPlainRow(stack, 2, "SMB_USER:", "");
            _txtPass = AddPlainRow(stack, 3, "SMB_PASSWORD:", "");
            _txtPass.UseSystemPasswordChar = true;
            _txtHost = AddPlainRow(stack, 4, "SERVER_HOST:", "");
            _txtPort = AddPlainRow(stack, 5, "SERVER_PORT:", "");

            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var note = new Label
            {
                Text =
                    "В выбранной папке создаётся подпапка ComputerScan_ДД_ММ_ГГГГ_ЧЧ_ММ с exe, .config, справочником и .env для share (inventory.csv).",
                AutoSize = true,
                MaximumSize = new Size(520, 0),
                Margin = new Padding(0, 10, 0, 8),
                Dock = DockStyle.Top
            };
            stack.Controls.Add(note, 0, 6);

            scroll.Controls.Add(stack);
            scroll.Resize += (s, e) =>
            {
                var w = scroll.ClientSize.Width - scroll.Padding.Horizontal;
                if (scroll.VerticalScroll.Visible) w -= SystemInformation.VerticalScrollBarWidth;
                if (w > 200) stack.Width = w;
            };

            Controls.Add(scroll);
            Controls.Add(buttons);
            DialogButtons.AttachAutoSizeOnShown(this);
            CancelButton = cancel;
        }

        private void OnAssemble(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_txtFolder.Text))
            {
                MessageBox.Show("Укажите папку для приложения сотрудника (введите путь или «Обзор…»).", Text,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            if (string.IsNullOrWhiteSpace(_txtSmb.Text))
            {
                var confirm = MessageBox.Show(
                    "Вы не указали папку общего обмена. Вы точно хотите продолжить?",
                    Text,
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2);
                if (confirm != DialogResult.Yes) return;
            }

            try
            {
                var refDir = string.IsNullOrWhiteSpace(_config.ReferenceExportFolder)
                    ? _appDir
                    : _config.ReferenceExportFolder;
                var refFile = ClientKitService.FindLatestReferenceCsv(refDir);
                var env = new EnvFileValues
                {
                    SmbPath = _txtSmb.Text.Trim(),
                    SmbUser = _txtUser.Text.Trim(),
                    SmbPassword = _txtPass.Text,
                    ServerHost = _txtHost.Text.Trim(),
                    ServerPort = _txtPort.Text.Trim()
                };
                var kit = ClientKitService.Assemble(_config.ClientExePath, refFile, _txtFolder.Text.Trim(), env);
                MessageBox.Show(
                    "Приложение сотрудника собрано:\n" + kit.DestinationFolder + "\n\n" +
                    string.Join("\n", kit.CopiedFiles.Select(Path.GetFileName)),
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private TextBox AddPathRow(TableLayoutPanel stack, int row, string caption, string pickerTitle, string value,
            bool allowNewFolder)
        {
            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var block = new Panel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0, 0, 0, 6)
            };

            var lbl = new Label
            {
                Text = caption,
                Dock = DockStyle.Top,
                Height = 22,
                TextAlign = ContentAlignment.BottomLeft
            };

            var line = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2
            };
            line.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            line.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            line.RowStyles.Add(new RowStyle(SizeType.Absolute, 32f));

            var box = new TextBox
            {
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top,
                Text = value ?? "",
                Margin = new Padding(0, 0, 6, 0)
            };

            var btn = DialogButtons.MakeBarButton("Обзор");
            btn.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            btn.Margin = new Padding(0, 0, 0, 0);

            void Pick()
            {
                if (!FolderPicker.TryPick(this, pickerTitle, box.Text, allowNewFolder, out var path)) return;
                box.Text = path;
            }

            btn.Click += (s, e) => Pick();

            line.Controls.Add(box, 0, 0);
            line.Controls.Add(btn, 1, 0);
            DialogButtons.RegisterBrowseRow(this, line, 0, box, btn);

            block.Controls.Add(line);
            block.Controls.Add(lbl);
            stack.Controls.Add(block, 0, row);
            return box;
        }

        private static TextBox AddPlainRow(TableLayoutPanel stack, int row, string caption, string value)
        {
            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var block = new Panel { Dock = DockStyle.Top, Height = 58, Margin = new Padding(0, 0, 0, 6) };
            var lbl = new Label
            {
                Text = caption,
                Dock = DockStyle.Top,
                Height = 22,
                TextAlign = ContentAlignment.BottomLeft
            };
            var box = new TextBox { Dock = DockStyle.Top, Height = 24, Text = value ?? "" };
            block.Controls.Add(box);
            block.Controls.Add(lbl);
            stack.Controls.Add(block, 0, row);
            return box;
        }
    }
}