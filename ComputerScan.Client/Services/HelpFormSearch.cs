using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace ComputerScan.Client.Services
{
    public static class HelpFormSearch
    {
        public static string NormalizeQuery(string query) => (query ?? "").Trim();

        public static bool Contains(string text, string query)
        {
            var q = NormalizeQuery(query);
            if (q.Length == 0) return true;
            return (text ?? "").IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0;
        }

        public static string BuildSectionSearchText(ClientHelpSection section)
        {
            if (section == null) return "";
            var parts = new List<string> { section.Title, section.ListCaption };
            if (section.Blocks == null) return string.Join("\n", parts);
            foreach (var block in section.Blocks)
            {
                if (!string.IsNullOrWhiteSpace(block.Text)) parts.Add(block.Text);
                if (!string.IsNullOrWhiteSpace(block.FigureCaption)) parts.Add(block.FigureCaption);
            }

            return string.Join("\n", parts);
        }

        public static bool SectionMatches(ClientHelpSection section, string query)
        {
            var q = NormalizeQuery(query);
            if (q.Length == 0) return true;
            return Contains(BuildSectionSearchText(section), q);
        }

        public static List<Label> CollectMatchingLabels(Control root, string query)
        {
            var q = NormalizeQuery(query);
            var list = new List<Label>();
            if (root == null || q.Length == 0) return list;
            CollectMatchingLabelsCore(root, q, list);
            return list;
        }

        private static void CollectMatchingLabelsCore(Control root, string query, IList<Label> list)
        {
            if (root is Label lbl && Contains(lbl.Text, query))
                list.Add(lbl);
            foreach (Control child in root.Controls)
                CollectMatchingLabelsCore(child, query, list);
        }

        public static void ClearHighlights(Control root)
        {
            if (root == null) return;
            ClearHighlightsCore(root);
        }

        private static void ClearHighlightsCore(Control root)
        {
            if (root is Label lbl)
                lbl.BackColor = Color.Transparent;
            foreach (Control child in root.Controls)
                ClearHighlightsCore(child);
        }

        public static void ApplyHighlights(IReadOnlyList<Label> matches, int activeIndex)
        {
            if (matches == null) return;
            for (var i = 0; i < matches.Count; i++)
            {
                var lbl = matches[i];
                if (lbl == null) continue;
                lbl.BackColor = i == activeIndex ? Color.Khaki : Color.LightYellow;
            }
        }

        public static Panel CreateSearchBar(Font font, Action onFind, Action onNext, Action onPrevious,
            out TextBox queryBox)
        {
            var bar = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 5,
                RowCount = 1,
                Padding = new Padding(0, 0, 0, 8),
                Margin = Padding.Empty
            };
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            var lbl = new Label
            {
                Text = "Поиск:",
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 6, 8, 0),
                Font = font
            };
            queryBox = new TextBox
            {
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top,
                Margin = new Padding(0, 3, 8, 0),
                MinimumSize = new Size(120, 23)
            };
            queryBox.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    onFind?.Invoke();
                }
            };

            var btnFind = MakeSearchButton("Найти", font, onFind);
            var btnPrev = MakeSearchButton("Пред.", font, onPrevious);
            var btnNext = MakeSearchButton("След.", font, onNext);

            bar.Controls.Add(lbl, 0, 0);
            bar.Controls.Add(queryBox, 1, 0);
            bar.Controls.Add(btnFind, 2, 0);
            bar.Controls.Add(btnPrev, 3, 0);
            bar.Controls.Add(btnNext, 4, 0);

            var wrap = new Panel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = Padding.Empty,
                Margin = Padding.Empty
            };
            wrap.Controls.Add(bar);
            return wrap;
        }

        private static Button MakeSearchButton(string text, Font font, Action click)
        {
            var b = new Button
            {
                Text = text,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0, 0, 6, 0),
                Padding = new Padding(10, 4, 10, 4),
                Font = font,
                UseVisualStyleBackColor = true
            };
            b.Click += (s, e) => click?.Invoke();
            return b;
        }
    }
}