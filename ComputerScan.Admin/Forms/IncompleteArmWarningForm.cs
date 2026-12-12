using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace ComputerScan.Admin.Forms
{
    internal sealed class IncompleteArmWarningForm : Form
    {
        public static void ShowWarning(IWin32Window owner, IList<string> messages)
        {
            if (messages == null || messages.Count == 0) return;
            using (var dlg = new IncompleteArmWarningForm(messages, confirmProceed: false))
                dlg.ShowDialog(owner);
        }

        public static bool AskProceedDespiteWarning(IWin32Window owner, IList<string> messages)
        {
            if (messages == null || messages.Count == 0) return true;
            using (var dlg = new IncompleteArmWarningForm(messages, confirmProceed: true))
                return dlg.ShowDialog(owner) == DialogResult.Yes;
        }

        private IncompleteArmWarningForm(IList<string> messages, bool confirmProceed)
        {
            Text = "Неполноценный состав АРМ";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Font;
            AutoScaleDimensions = new SizeF(96F, 96F);
            Font = new Font("Segoe UI", 9f);
            MinimumSize = new Size(480, 300);
            ClientSize = new Size(520, confirmProceed ? 400 : 340);
            Padding = new Padding(12);

            var intro =
                "Для полноценного АРМ на рабочем месте нужны компьютер и монитор.\r\n\r\nОбнаружены проблемы:";
            var introLabel = new Label
            {
                Text = intro,
                AutoSize = true,
                Dock = DockStyle.Top,
                MaximumSize = new Size(480, 0),
                Padding = new Padding(0, 0, 0, 8)
            };

            var body = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Dock = DockStyle.Fill,
                BackColor = SystemColors.Window,
                BorderStyle = BorderStyle.FixedSingle,
                Text = string.Join(Environment.NewLine + Environment.NewLine, messages)
            };

            var footer = new Panel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(0, 8, 0, 0)
            };

            Button yes;
            Button no;
            if (confirmProceed)
            {
                footer.Controls.Add(BuildConfirmButtonBar(out yes, out no));
                footer.Controls.Add(new Label
                {
                    Text = "Всё равно выполнить операцию?",
                    AutoSize = true,
                    Dock = DockStyle.Top,
                    Padding = new Padding(0, 0, 0, 6),
                    Font = new Font(Font, FontStyle.Bold)
                });
                AcceptButton = yes;
                CancelButton = no;
            }
            else
            {
                footer.Controls.Add(BuildOkButtonBar(out yes));
                AcceptButton = yes;
            }

            Controls.Add(body);
            Controls.Add(footer);
            Controls.Add(introLabel);

            Shown += (s, e) => DialogButtons.RefreshAutoSizedButtons(this);
        }

        private static Control BuildConfirmButtonBar(out Button yes, out Button no)
        {
            no = DialogButtons.MakeDialogButton("Отмена", DialogResult.Cancel);
            yes = DialogButtons.MakeDialogButton("Да, выполнить", DialogResult.Yes);
            return DialogButtons.MakeDialogButtonBar(no, yes);
        }

        private static Control BuildOkButtonBar(out Button ok)
        {
            ok = DialogButtons.MakeDialogButton("OK", DialogResult.OK);
            return DialogButtons.MakeDialogButtonBar(ok);
        }
    }
}