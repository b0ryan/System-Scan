using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using ComputerScan.Client.Services;

namespace ComputerScan.Client.Forms
{
    /// <summary>Подсветка и навигация по вхождениям в тексте справки.</summary>
    public sealed class HelpFormView
    {
        private readonly Panel _contentHost;
        private readonly List<Label> _matchLabels = new List<Label>();
        private int _matchIndex = -1;
        private string _activeQuery = "";

        public HelpFormView(Panel contentHost)
        {
            _contentHost = contentHost;
        }

        public string ActiveQuery => _activeQuery;
        public int MatchCount => _matchLabels.Count;

        public void ResetMatches()
        {
            HelpFormSearch.ClearHighlights(_contentHost);
            _matchLabels.Clear();
            _matchIndex = -1;
            _activeQuery = "";
        }

        public void ShowPlainMessage(string message, int contentWidth)
        {
            ResetMatches();
            _contentHost.Controls.Clear();
            _contentHost.Controls.Add(new Label
            {
                Text = message ?? "",
                AutoSize = true,
                MaximumSize = new Size(contentWidth, int.MaxValue),
                Location = new Point(8, 8),
                UseMnemonic = false
            });
        }

        public void ShowSimpleSection(string title, IEnumerable<string> paragraphs, int contentWidth, Font font)
        {
            ResetMatches();
            _contentHost.Controls.Clear();
            _contentHost.AutoScrollPosition = new Point(0, 0);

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

            if (!string.IsNullOrWhiteSpace(title))
            {
                flow.Controls.Add(new Label
                {
                    Text = title,
                    AutoSize = true,
                    MaximumSize = new Size(contentWidth, int.MaxValue),
                    Font = new Font(font.FontFamily, 11f, FontStyle.Bold),
                    Margin = new Padding(0, 0, 0, 16),
                    UseMnemonic = false
                });
            }

            if (paragraphs != null)
            {
                foreach (var p in paragraphs)
                {
                    if (string.IsNullOrWhiteSpace(p)) continue;
                    flow.Controls.Add(new Label
                    {
                        Text = p,
                        AutoSize = true,
                        MaximumSize = new Size(contentWidth, int.MaxValue),
                        Font = font,
                        Margin = new Padding(0, 0, 0, 12),
                        UseMnemonic = false
                    });
                }
            }

            _contentHost.Controls.Add(flow);
        }

        public void RefreshHighlights(string query, bool scrollToActive)
        {
            HelpFormSearch.ClearHighlights(_contentHost);
            _activeQuery = HelpFormSearch.NormalizeQuery(query);
            _matchLabels.Clear();
            _matchIndex = -1;
            if (_activeQuery.Length == 0) return;

            _matchLabels.AddRange(HelpFormSearch.CollectMatchingLabels(_contentHost, _activeQuery));
            if (_matchLabels.Count == 0) return;
            _matchIndex = 0;
            ApplyHighlight(scrollToActive);
        }

        public bool StepMatch(bool forward)
        {
            if (_matchLabels.Count == 0 || _activeQuery.Length == 0) return false;
            if (forward)
                _matchIndex = (_matchIndex + 1) % _matchLabels.Count;
            else
                _matchIndex = (_matchIndex - 1 + _matchLabels.Count) % _matchLabels.Count;
            ApplyHighlight(true);
            return true;
        }

        private void ApplyHighlight(bool scroll)
        {
            HelpFormSearch.ApplyHighlights(_matchLabels, _matchIndex);
            if (!scroll || _matchIndex < 0 || _matchIndex >= _matchLabels.Count) return;
            var lbl = _matchLabels[_matchIndex];
            if (lbl?.Parent != null)
                _contentHost.ScrollControlIntoView(lbl);
        }
    }
}