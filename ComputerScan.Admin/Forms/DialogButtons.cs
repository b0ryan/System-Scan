using System;
using System.Drawing;
using System.Windows.Forms;

namespace ComputerScan.Admin.Forms
{
    internal static class DialogButtons
    {
        public static Button MakeBarButton(string text)
        {
            return new Button
            {
                Text = text,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                AutoEllipsis = false,
                Padding = new Padding(10, 6, 10, 6),
                Margin = new Padding(0, 0, 8, 4),
                TextAlign = ContentAlignment.MiddleCenter,
                UseVisualStyleBackColor = true
            };
        }

        public static Button MakeDialogButton(string text, DialogResult dialogResult = DialogResult.None)
        {
            return new Button
            {
                Text = text,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                AutoEllipsis = false,
                Padding = new Padding(14, 6, 14, 6),
                Margin = new Padding(6, 0, 0, 0),
                MinimumSize = new Size(80, 0),
                TextAlign = ContentAlignment.MiddleCenter,
                UseVisualStyleBackColor = true,
                DialogResult = dialogResult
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
                Padding = new Padding(0, 4, 0, 0)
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
                btn.Margin = new Padding(6, 0, 0, 0);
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

        /// <summary>После AutoScale/DPI пересчитать размер кнопок, чтобы текст не обрезался.</summary>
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

        private static void ApplyPreferredButtonSize(Button b)
        {
            b.AutoEllipsis = false;
            b.AutoSize = true;
            b.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            b.MinimumSize = Size.Empty;
            b.MaximumSize = Size.Empty;
            var preferred = b.GetPreferredSize(Size.Empty);
            if (preferred.Width > 0 && preferred.Height > 0)
                b.Size = preferred;
        }
    }
}