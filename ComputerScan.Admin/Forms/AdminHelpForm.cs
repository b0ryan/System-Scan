using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using ComputerScan.Client.Forms;
using ComputerScan.Client.Services;

namespace ComputerScan.Admin.Forms
{
    /// <summary>Окно справки администратора (заглушка до готовности текста и оглавления).</summary>
    public sealed class AdminHelpForm : Form
    {
        private sealed class AdminHelpSection
        {
            public string ListCaption { get; set; }
            public string Title { get; set; }
            public string[] Paragraphs { get; set; }
        }

        private readonly IList<AdminHelpSection> _data;
        private readonly ListBox _sections;
        private readonly Panel _contentHost;
        private readonly HelpFormView _helpView;
        private TextBox _txtSearch;
        private Panel _footer;
        private FlowLayoutPanel _footerBar;
        private bool _suppressSectionChange;

        public AdminHelpForm()
        {
            Text = "Справка — приложение администратора";
            MinimumSize = new Size(720, 480);
            ClientSize = new Size(960, 640);
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = false;
            Font = new Font("Segoe UI", 9f);
            Padding = new Padding(8);

            _data = new List<AdminHelpSection>
            {
                new AdminHelpSection
                {
                    ListCaption = "1. Общие сведения",
                    Title = "1. Общие сведения",
                    Paragraphs = new[]
                    {
                        "Инструкция для администратора в подготовке.",
                        "Оглавление и текст разделов будут добавлены позже.",
                        "Пока можно пользоваться поиском по этому тексту."
                    }
                }
            };

            var searchBar = HelpFormSearch.CreateSearchBar(Font, RunSearch, () => FindNextMatch(true),
                () => FindNextMatch(false), out _txtSearch);

            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                SplitterDistance = 200,
                Panel1MinSize = 120,
                FixedPanel = FixedPanel.Panel1,
                SplitterWidth = 5
            };

            _sections = new ListBox
            {
                Dock = DockStyle.Fill,
                IntegralHeight = false,
                BorderStyle = BorderStyle.FixedSingle
            };
            foreach (var s in _data)
                _sections.Items.Add(s);
            _sections.DisplayMember = nameof(AdminHelpSection.ListCaption);
            _sections.SelectedIndexChanged += (s, e) =>
            {
                if (_suppressSectionChange) return;
                ShowSection(SelectedSection());
                RefreshContentHighlights(scrollToActive: false);
            };
            split.Panel1.Controls.Add(_sections);

            _contentHost = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = SystemColors.Window,
                Padding = new Padding(4, 0, 0, 0)
            };
            split.Panel2.Controls.Add(_contentHost);
            _helpView = new HelpFormView(_contentHost);
            _contentHost.Resize += (s, e) => ShowSection(SelectedSection());

            _footer = new Panel
            {
                Dock = DockStyle.Bottom,
                Padding = new Padding(8, 6, 8, 8),
                MinimumSize = new Size(0, 40)
            };
            _footerBar = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };

            var close = new Button
            {
                Text = "Закрыть",
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                DialogResult = DialogResult.Cancel,
                Margin = new Padding(0, 0, 0, 0),
                Padding = new Padding(10, 4, 10, 4),
                UseVisualStyleBackColor = true
            };
            _footerBar.Controls.Add(close);
            _footer.Controls.Add(_footerBar);
            _footer.Resize += (s, e) => LayoutFooterBar();
            Shown += (s, e) => LayoutFooterBar();

            Controls.Add(split);
            Controls.Add(searchBar);
            Controls.Add(_footer);
            CancelButton = close;

            ApplySectionFilter("");
            if (_sections.Items.Count > 0)
                _sections.SelectedIndex = 0;
        }

        private AdminHelpSection SelectedSection() => _sections.SelectedItem as AdminHelpSection;

        private static bool SectionMatches(AdminHelpSection section, string query)
        {
            if (section == null) return false;
            var text = section.Title + "\n" + string.Join("\n", section.Paragraphs ?? Array.Empty<string>());
            return HelpFormSearch.Contains(text, query);
        }

        private void ShowSection(AdminHelpSection section)
        {
            if (section == null) return;
            var w = Math.Max(320, _contentHost.ClientSize.Width - 36);
            _helpView.ShowSimpleSection(section.Title, section.Paragraphs, w, Font);
            RefreshContentHighlights(scrollToActive: false);
        }

        private void RunSearch()
        {
            var q = HelpFormSearch.NormalizeQuery(_txtSearch.Text);
            ApplySectionFilter(q);
            if (_sections.Items.Count == 0)
            {
                _helpView.ShowPlainMessage(
                    q.Length == 0
                        ? "В справке нет разделов."
                        : "По запросу «" + q + "» ничего не найдено.",
                    Math.Max(320, _contentHost.ClientSize.Width - 36));
                return;
            }

            if (_sections.SelectedIndex < 0)
                _sections.SelectedIndex = 0;
            else
                ShowSection(SelectedSection());

            RefreshContentHighlights(scrollToActive: q.Length > 0);
        }

        private void FindNextMatch(bool forward)
        {
            var q = HelpFormSearch.NormalizeQuery(_txtSearch.Text);
            if (q.Length == 0) return;

            if (!string.Equals(_helpView.ActiveQuery, q, StringComparison.Ordinal))
            {
                RunSearch();
                return;
            }

            if (_helpView.StepMatch(forward))
                return;

            if (_sections.Items.Count <= 1) return;

            var start = _sections.SelectedIndex;
            if (start < 0) start = 0;
            var count = _sections.Items.Count;
            for (var step = 1; step < count; step++)
            {
                var idx = forward
                    ? (start + step) % count
                    : (start - step + count) % count;
                _suppressSectionChange = true;
                try
                {
                    _sections.SelectedIndex = idx;
                }
                finally
                {
                    _suppressSectionChange = false;
                }

                ShowSection(SelectedSection());
                _helpView.RefreshHighlights(q, true);
                if (_helpView.MatchCount > 0) return;
            }
        }

        private void ApplySectionFilter(string query)
        {
            _suppressSectionChange = true;
            try
            {
                _sections.Items.Clear();
                foreach (var s in _data)
                {
                    if (SectionMatches(s, query))
                        _sections.Items.Add(s);
                }
            }
            finally
            {
                _suppressSectionChange = false;
            }
        }

        private void RefreshContentHighlights(bool scrollToActive)
        {
            var q = HelpFormSearch.NormalizeQuery(_txtSearch.Text);
            _helpView.RefreshHighlights(q, scrollToActive && q.Length > 0);
        }

        private void LayoutFooterBar()
        {
            if (_footer == null || _footerBar == null) return;
            _footerBar.PerformLayout();
            var barH = _footerBar.PreferredSize.Height;
            if (barH < 28) barH = 28;
            var needH = barH + _footer.Padding.Vertical;
            if (_footer.Height != needH)
                _footer.Height = needH;
            var x = _footer.ClientSize.Width - _footerBar.Width - _footer.Padding.Right;
            if (x < _footer.Padding.Left) x = _footer.Padding.Left;
            _footerBar.Location = new Point(x, _footer.Padding.Top);
        }
    }
}