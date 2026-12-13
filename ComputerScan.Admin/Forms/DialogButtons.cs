using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace ComputerScan.Admin.Forms
{
    internal static class DialogButtons
    {
        private static readonly Dictionary<Form, List<Action>> BrowseRowSyncs = new Dictionary<Form, List<Action>>();
        private const int BorderChromeWidth = 14;
        private const int BorderChromeHeight = 18;

        public static Button MakeBarButton(string text)
        {
            var b = CreateSizedButton(text, bar: true);
            b.Margin = new Padding(0, 0, 8, 6);
            return b;
        }

        public static Button MakeDialogButton(string text, DialogResult dialogResult = DialogResult.None)
        {
            var b = CreateSizedButton(text, bar: false);
            b.Margin = new Padding(6, 0, 0, 0);
            b.MinimumSize = new Size(80, 0);
            b.DialogResult = dialogResult;
            return b;
        }

        private static Button CreateSizedButton(string text, bool bar)
        {
            var padH = bar ? 12 : 14;
            var padV = bar ? 8 : 9;
            return new Button
            {
                Text = NormalizeButtonCaption(text),
                AutoSize = false,
                AutoEllipsis = false,
                UseCompatibleTextRendering = true,
                Padding = new Padding(padH, padV, padH, padV),
                TextAlign = ContentAlignment.MiddleCenter,
                UseVisualStyleBackColor = true
            };
        }

        /// <summary>Панель с кнопками справа; порядок слева направо (например Отмена, OK).</summary>
        public static Control MakeDialogButtonBar(params Button[] leftToRight)
        {
            var wrap = new Panel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Top,
                Padding = new Padding(0, 6, 0, 0)
            };
            var flow = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(0, 0)
            };

            for (var i = leftToRight.Length - 1; i >= 0; i--)
            {
                var btn = leftToRight[i];
                btn.Margin = new Padding(8, 0, 0, 0);
                flow.Controls.Add(btn);
            }

            wrap.Controls.Add(flow);
            wrap.Resize += (s, e) => AlignFlowRight(wrap, flow);
            wrap.HandleCreated += (s, e) => AlignFlowRight(wrap, flow);
            return wrap;
        }

        private static void AlignFlowRight(Panel wrap, FlowLayoutPanel flow)
        {
            if (wrap.ClientSize.Width <= 0) return;
            flow.Left = Math.Max(0, wrap.ClientSize.Width - flow.Width);
        }

        /// <summary>После показа формы пересчитать все кнопки (DPI, шрифт).</summary>
        public static void AttachAutoSizeOnShown(Form form)
        {
            if (form == null) return;
            form.Shown += (s, e) =>
            {
                RefreshAutoSizedButtons(form);
                if (BrowseRowSyncs.TryGetValue(form, out var syncs))
                {
                    foreach (var sync in syncs)
                        sync();
                }
            };
            form.FormClosed += (_, __) => BrowseRowSyncs.Remove(form);
        }

        /// <summary>Поле ввода и «Обзор» одной высоты; после <see cref="AttachAutoSizeOnShown"/> синхронизируется повторно.</summary>
        public static void RegisterBrowseRow(Form form, TableLayoutPanel table, int row, TextBox box, Button browse)
        {
            if (form == null) return;
            if (!BrowseRowSyncs.TryGetValue(form, out var list))
            {
                list = new List<Action>();
                BrowseRowSyncs[form] = list;
            }

            list.Add(() => SyncBrowseField(table, row, box, browse));
            SyncBrowseField(table, row, box, browse);
        }

        public static void SyncBrowseField(TableLayoutPanel table, int row, TextBox box, Button browse)
        {
            if (browse == null || box == null) return;
            ApplyPreferredButtonSize(browse);
            var h = browse.Height;
            box.Height = h;
            if (table != null && row >= 0 && row < table.RowStyles.Count)
                table.RowStyles[row] = new RowStyle(SizeType.Absolute, h);
        }

        public static void RefreshAutoSizedButtons(Control container)
        {
            if (container == null) return;
            foreach (Control child in container.Controls)
            {
                if (child is Button b)
                    ApplyPreferredButtonSize(b);
                if (child.HasChildren)
                    RefreshAutoSizedButtons(child);
            }

            container.PerformLayout();
        }

        internal static void ApplyPreferredButtonSize(Button b)
        {
            if (b == null) return;
            b.AutoEllipsis = false;
            b.UseCompatibleTextRendering = true;
            b.AutoSize = false;

            var text = NormalizeButtonCaption(b.Text ?? "");
            if (!string.Equals(b.Text, text, StringComparison.Ordinal))
                b.Text = text;
            var textSize = TextRenderer.MeasureText(
                text,
                b.Font,
                new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.SingleLine | TextFormatFlags.TextBoxControl);

            var pad = b.Padding;
            var w = textSize.Width + pad.Horizontal + BorderChromeWidth;
            var h = textSize.Height + pad.Vertical + BorderChromeHeight;
            var minH = b.Font.Height + pad.Vertical + BorderChromeHeight;
            if (h < minH) h = minH;
            if (w < b.MinimumSize.Width) w = b.MinimumSize.Width;

            b.Size = new Size(w, h);
        }

        /// <summary>Убирает «…» в конце — в подписях кнопок не показываем псевдо-обрезку.</summary>
        private static string NormalizeButtonCaption(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var t = text.TrimEnd();
            if (t.Length > 1 && t.EndsWith("…", StringComparison.Ordinal))
                return t.Substring(0, t.Length - 1).TrimEnd();
            if (t.Length > 3 && t.EndsWith("...", StringComparison.Ordinal))
                return t.Substring(0, t.Length - 3).TrimEnd();
            return t;
        }
    }
}