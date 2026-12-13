using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using ComputerScan.Client.Services;

namespace ComputerScan.Client.Forms
{
    public sealed class ClientHelpForm : Form
    {
        private readonly string _appDir;
        private readonly ListBox _sections;
        private readonly Panel _contentHost;
        private readonly IList<ClientHelpSection> _data;
        private ClientHelpSection _currentSection;
        private int _lastRenderWidth = -1;
        private Panel _footer;
        private FlowLayoutPanel _footerBar;
        private TextBox _txtSearch;
        private HelpFormView _helpView;
        private bool _suppressSectionChange;

        public ClientHelpForm(string appDir)
        {
            _appDir = appDir;
            Text = "Справка — ComputerScan";
            MinimumSize = new Size(820, 520);
            ClientSize = new Size(1080, 740);
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = false;
            Font = new Font("Segoe UI", 9f);
            Padding = new Padding(8);

            _data = ClientHelpInstruction.Load(appDir);

            var searchBar = HelpFormSearch.CreateSearchBar(Font, RunSearch, () => FindNextMatch(true),
                () => FindNextMatch(false), out _txtSearch);

            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                SplitterDistance = 200,
                Panel1MinSize = 150,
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
            _sections.DisplayMember = "ListCaption";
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
                BackColor = SystemColors.Window
            };
            split.Panel2.Controls.Add(_contentHost);
            split.Panel2.Padding = new Padding(4, 0, 0, 0);
            _helpView = new HelpFormView(_contentHost);
            _contentHost.Resize += (s, e) =>
            {
                if (_currentSection != null)
                    RenderSection(_currentSection);
            };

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

            var close = MakeFooterButton("Закрыть", DialogResult.Cancel);
            var pdf = MakeFooterButton("Открыть PDF");
            var docx = MakeFooterButton("Открыть Word");
            docx.Margin = new Padding(0, 0, 0, 0);
            pdf.Click += (s, e) =>
            {
                var docs = ClientHelpPaths.ResolveDocsFolder(_appDir);
                OpenDoc(ClientHelpPaths.InstructionPdfPath(docs));
            };
            docx.Click += (s, e) =>
            {
                var docs = ClientHelpPaths.ResolveDocsFolder(_appDir);
                OpenDoc(ClientHelpPaths.InstructionDocxPath(docs));
            };
            _footerBar.Controls.Add(docx);
            _footerBar.Controls.Add(pdf);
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

        private void RunSearch()
        {
            var q = HelpFormSearch.NormalizeQuery(_txtSearch.Text);
            ApplySectionFilter(q);
            if (_sections.Items.Count == 0)
            {
                _currentSection = null;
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
                    if (HelpFormSearch.SectionMatches(s, query))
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

        private static Button MakeFooterButton(string text, DialogResult result = DialogResult.None)
        {
            var b = new Button
            {
                Text = text,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                DialogResult = result,
                Anchor = AnchorStyles.None,
                Margin = new Padding(8, 0, 0, 0),
                Padding = new Padding(10, 4, 10, 4),
                UseVisualStyleBackColor = true
            };
            return b;
        }

        private ClientHelpSection SelectedSection() =>
            _sections.SelectedItem as ClientHelpSection;

        private void OpenDoc(string fullPath)
        {
            var docs = ClientHelpPaths.ResolveDocsFolder(_appDir);
            ClientHelpPaths.OpenExternal(fullPath, this);
        }

        private void ShowSection(ClientHelpSection section)
        {
            _currentSection = section;
            _lastRenderWidth = -1;
            RenderSection(section);
        }

        private void RenderSection(ClientHelpSection section)
        {
            if (section == null) return;

            var contentWidth = Math.Max(320, _contentHost.ClientSize.Width - 36);
            if (_contentHost.Controls.Count > 0 && contentWidth == _lastRenderWidth)
                return;
            _lastRenderWidth = contentWidth;

            DisposeHelpImages(_contentHost);
            _contentHost.Controls.Clear();
            _contentHost.AutoScrollPosition = new Point(0, 0);

            var docs = ClientHelpPaths.ResolveDocsFolder(_appDir);
            var imagesDir = ClientHelpPaths.ImagesFolder(docs);

            var flow = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Width = contentWidth,
                Location = new Point(8, 8),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };

            flow.Controls.Add(MakeParagraphLabel(section.Title, contentWidth, bold: true, bottomMargin: 16));

            foreach (var block in section.Blocks)
            {
                if (!string.IsNullOrWhiteSpace(block.Text))
                    flow.Controls.Add(MakeParagraphLabel(block.Text, contentWidth, bold: false, bottomMargin: 12));

                if (!block.FigureNumber.HasValue) continue;

                var imgPath = ClientHelpPaths.ImagePath(imagesDir, block.FigureNumber.Value);
                if (!string.IsNullOrEmpty(imgPath))
                {
                    try
                    {
                        using (var src = Image.FromFile(imgPath))
                        {
                            var pic = new PictureBox
                            {
                                Image = new Bitmap(src),
                                SizeMode = PictureBoxSizeMode.Zoom,
                                Width = contentWidth,
                                Height = ScaleImageHeight(src, contentWidth),
                                Margin = new Padding(0, 4, 0, 8),
                                BorderStyle = BorderStyle.FixedSingle
                            };
                            flow.Controls.Add(pic);
                        }
                    }
                    catch
                    {
                        /* skip broken image */
                    }
                }

                var cap = string.IsNullOrWhiteSpace(block.FigureCaption)
                    ? "Рисунок " + block.FigureNumber
                    : "Рисунок " + block.FigureNumber + ": " + block.FigureCaption;
                flow.Controls.Add(MakeParagraphLabel(cap, contentWidth, bold: false, bottomMargin: 16,
                    foreColor: SystemColors.GrayText));
            }

            _contentHost.Controls.Add(flow);
            RefreshContentHighlights(scrollToActive: false);
        }

        private Label MakeParagraphLabel(string text, int contentWidth, bool bold, int bottomMargin,
            Color? foreColor = null)
        {
            return new Label
            {
                Text = text ?? "",
                AutoSize = true,
                MaximumSize = new Size(contentWidth, int.MaxValue),
                Font = bold ? new Font(Font.FontFamily, 11f, FontStyle.Bold) : Font,
                ForeColor = foreColor ?? ForeColor,
                Margin = new Padding(0, 0, 0, bottomMargin),
                UseMnemonic = false
            };
        }

        private static int ScaleImageHeight(Image img, int targetWidth)
        {
            if (img == null || img.Width <= 0) return 200;
            var h = (int)Math.Round(targetWidth * (img.Height / (double)img.Width));
            if (h > 420) h = 420;
            if (h < 140) h = 140;
            return h;
        }

        private static void DisposeHelpImages(Control root)
        {
            if (root == null) return;
            if (root is PictureBox pb && pb.Image != null)
            {
                pb.Image.Dispose();
                pb.Image = null;
            }

            foreach (Control child in root.Controls)
                DisposeHelpImages(child);
        }
    }
}