using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace ComputerScan.Client.Services
{
    public sealed class ClientHelpBlock
    {
        public string Text { get; set; }
        public int? FigureNumber { get; set; }
        public string FigureCaption { get; set; }
    }

    public sealed class ClientHelpSection
    {
        public int Number { get; set; }
        public string Title { get; set; }
        public string ListCaption { get; set; }
        public IList<ClientHelpBlock> Blocks { get; set; }
    }

    public static class ClientHelpInstruction
    {
        private static readonly Regex FigureLine =
            new Regex(@"^>>>\s*РИСУНОК\s+(\d+)\s*:\s*(.*)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex SectionStart =
            new Regex(@"-{10,}\s*\r?\n(\d+)\.\s+([^\r\n]+)\s*\r?\n-{10,}\s*\r?\n", RegexOptions.Compiled);

        public static IList<ClientHelpSection> Load(string appDir)
        {
            var docs = ClientHelpPaths.ResolveDocsFolder(appDir);
            var txtPath = ClientHelpPaths.InstructionTextPath(docs);
            if (!File.Exists(txtPath))
                return new List<ClientHelpSection> { FallbackSection() };

            var text = File.ReadAllText(txtPath, Encoding.UTF8);
            return Parse(text);
        }

        public static IList<ClientHelpSection> Parse(string text)
        {
            var sections = new List<ClientHelpSection>();
            var src = text ?? "";
            var matches = SectionStart.Matches(src);
            for (var i = 0; i < matches.Count; i++)
            {
                var m = matches[i];
                var num = int.Parse(m.Groups[1].Value);
                var rawTitle = m.Groups[2].Value.Trim();
                if (num == 8 && rawTitle.IndexOf("СПИСОК ИЛЛЮСТРАЦИЙ", StringComparison.OrdinalIgnoreCase) >= 0)
                    break;

                var bodyStart = m.Index + m.Length;
                var bodyEnd = i + 1 < matches.Count ? matches[i + 1].Index : src.Length;
                var body = src.Substring(bodyStart, bodyEnd - bodyStart);
                sections.Add(new ClientHelpSection
                {
                    Number = num,
                    Title = FormatSectionTitle(m.Groups[1].Value, rawTitle),
                    ListCaption = m.Groups[1].Value + ". " + TitleCase(rawTitle),
                    Blocks = ParseBlocks(body)
                });
            }

            if (sections.Count == 0)
                sections.Add(FallbackSection());
            return sections;
        }

        private static List<ClientHelpBlock> ParseBlocks(string body)
        {
            var blocks = new List<ClientHelpBlock>();
            var para = new StringBuilder();
            var lines = body.Split(new[] { "\n" }, StringSplitOptions.None);
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i].TrimEnd();
                var fig = FigureLine.Match(line.TrimStart());
                if (fig.Success)
                {
                    FlushParagraph(blocks, para);
                    var caption = new StringBuilder(fig.Groups[2].Value.Trim());
                    for (var j = i + 1; j < lines.Length; j++)
                    {
                        var next = lines[j].TrimEnd();
                        if (next.Length == 0) break;
                        if (next.StartsWith(">>>", StringComparison.Ordinal)) break;
                        if (next.TrimStart().Length > 0 && char.IsWhiteSpace(lines[j], 0))
                        {
                            if (caption.Length > 0) caption.Append(' ');
                            caption.Append(next.Trim());
                            i = j;
                            continue;
                        }

                        break;
                    }

                    blocks.Add(new ClientHelpBlock
                    {
                        FigureNumber = int.Parse(fig.Groups[1].Value),
                        FigureCaption = caption.ToString()
                    });
                    continue;
                }

                if (line.StartsWith(">>>", StringComparison.Ordinal)) continue;
                para.AppendLine(line);
            }

            FlushParagraph(blocks, para);
            return blocks;
        }

        private static void FlushParagraph(List<ClientHelpBlock> blocks, StringBuilder para)
        {
            var t = para.ToString().Trim();
            para.Clear();
            if (t.Length == 0) return;
            blocks.Add(new ClientHelpBlock { Text = t });
        }

        private static string FormatSectionTitle(string num, string rawTitle) =>
            num + ". " + TitleCase(rawTitle);

        private static string TitleCase(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "";
            var lower = s.ToLowerInvariant();
            if (lower.Length == 1) return lower.ToUpperInvariant();
            return char.ToUpperInvariant(lower[0]) + lower.Substring(1);
        }

        private static ClientHelpSection FallbackSection() => new ClientHelpSection
        {
            Number = 1,
            Title = "1. Справка",
            ListCaption = "1. Справка",
            Blocks = new List<ClientHelpBlock>
            {
                new ClientHelpBlock
                {
                    Text =
                        "Файл инструкции не найден в папке docs рядом с программой.\nОбратитесь к администратору или откройте PDF/Word, если они есть в комплекте."
                }
            }
        };
    }
}