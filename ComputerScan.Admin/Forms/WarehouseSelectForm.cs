using System;
using System.Drawing;
using System.Windows.Forms;
using ComputerScan.Admin.Data;
using ComputerScan.Admin.Services;

namespace ComputerScan.Admin.Forms
{
    internal sealed class WarehouseSelectForm : Form
    {
        private readonly ComboBox _cmb;

        public string WarehouseName
        {
            get
            {
                if (_cmb.SelectedItem is WarehouseRefRow row)
                    return (row.Name ?? "").Trim();
                return ExtractWarehouseName(_cmb.Text);
            }
        }

        private static string ExtractWarehouseName(string text)
        {
            var t = (text ?? "").Trim();
            if (t.Length == 0) return "";
            var sep = t.IndexOf(" — ", StringComparison.Ordinal);
            return sep > 0 ? t.Substring(0, sep).Trim() : t;
        }

        public WarehouseSelectForm(string databasePath)
        {
            Text = "Склад";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Font;
            AutoScaleDimensions = new SizeF(96F, 96F);
            Font = new Font("Segoe UI", 9f);
            MinimumSize = new Size(400, 140);
            ClientSize = new Size(440, 150);
            Padding = new Padding(12);

            var lbl = new Label
            {
                Text = "Выберите склад из списка или введите новое название:",
                AutoSize = true,
                Dock = DockStyle.Top,
                Padding = new Padding(0, 0, 0, 8)
            };
            _cmb = new ComboBox
            {
                Dock = DockStyle.Top,
                Height = 28,
                DropDownStyle = ComboBoxStyle.DropDown
            };
            using (var conn = DatabaseInitializer.Open(databasePath))
            {
                foreach (var w in WarehouseRefRepository.ListAll(conn))
                    _cmb.Items.Add(w);
            }
            if (_cmb.Items.Count > 0) _cmb.SelectedIndex = 0;

            var footer = new Panel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(0, 10, 0, 0)
            };
            var cancel = DialogButtons.MakeDialogButton("Отмена", DialogResult.Cancel);
            var ok = DialogButtons.MakeDialogButton("OK", DialogResult.OK);
            AcceptButton = ok;
            CancelButton = cancel;
            footer.Controls.Add(DialogButtons.MakeDialogButtonBar(cancel, ok));

            var spacer = new Panel { Dock = DockStyle.Fill, Height = 8 };

            Controls.Add(spacer);
            Controls.Add(footer);
            Controls.Add(_cmb);
            Controls.Add(lbl);

            DialogButtons.AttachAutoSizeOnShown(this);
        }
    }
}