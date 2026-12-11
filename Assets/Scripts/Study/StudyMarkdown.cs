using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

internal static class StudyMarkdown
{
    private const int MaximumBytes = 2 * 1024 * 1024;
    private static readonly Regex InlineCard = new Regex(@"^(.+?)(:::|::)(.+)$");
    private static readonly Regex Cloze = new Regex(@"==(\S(?:.*?\S)?)==");
    private static readonly Regex Heading = new Regex(@"^#{1,6}\s+");
    private static readonly Regex ListMarker = new Regex(@"^\s*(?:[-*+]|\d+\.)\s+");
    private static readonly string BacktickFence = new string((char)96, 3);

    internal static List<StudyCard> Read(string path)
    {
        if (new FileInfo(path).Length > MaximumBytes)
            throw new IOException("Markdown 文件超过 2 MB。请拆分文件后重新导入。");
        using var reader = new StreamReader(path, new UTF8Encoding(false, true), true);
        return Parse(reader.ReadToEnd(), Path.GetFullPath(path));
    }

    internal static List<StudyCard> Parse(string markdown, string source)
    {
        var cards = new List<StudyCard>();
        var block = new List<string>();
        char fence = '\0';
        bool collectingAnswer = false;
        string multiQuestion = null;
        bool reversed = false;

        foreach (string raw in markdown.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            string line = raw.Trim();
            if (line.StartsWith("~~~", StringComparison.Ordinal) ||
                line.StartsWith(BacktickFence, StringComparison.Ordinal))
            {
                if (fence == '\0')
                {
                    if (!collectingAnswer)
                        Flush();
                    fence = line[0];
                }
                else if (fence == line[0])
                    fence = '\0';
                if (collectingAnswer)
                    block.Add(raw);
                continue;
            }

            if (fence != '\0')
            {
                if (collectingAnswer)
                    block.Add(raw);
                continue;
            }

            if ((line == "?" || line == "??") && block.Count > 0 && !collectingAnswer)
            {
                multiQuestion = string.Join("\n", block);
                reversed = line == "??";
                collectingAnswer = true;
                block.Clear();
                continue;
            }

            if (line.Length == 0 || Heading.IsMatch(line))
            {
                Flush();
                continue;
            }
            block.Add(collectingAnswer ? raw : ListMarker.Replace(line, ""));
        }
        Flush();
        return cards;

        void Flush()
        {
            if (collectingAnswer)
            {
                Add(multiQuestion, string.Join("\n", block), reversed);
                collectingAnswer = false;
            }
            else
            {
                foreach (string line in block)
                    ParseLine(line);
            }
            block.Clear();
        }

        void ParseLine(string line)
        {
            Match inline = InlineCard.Match(line);
            if (inline.Success)
            {
                Add(inline.Groups[1].Value, inline.Groups[3].Value, inline.Groups[2].Length == 3);
                return;
            }

            foreach (Match match in Cloze.Matches(line))
            {
                string question = line.Substring(0, match.Index) + "［…］" +
                                  line.Substring(match.Index + match.Length);
                Add(Cloze.Replace(question, "$1"), Cloze.Replace(line, "$1"), false);
            }
        }

        void Add(string question, string answer, bool reverse)
        {
            question = question.Trim();
            answer = answer.Trim();
            if (question.Length == 0 || answer.Length == 0)
                return;
            cards.Add(new StudyCard { question = question, answer = answer, source = source });
            if (reverse && question != answer)
                cards.Add(new StudyCard { question = answer, answer = question, source = source });
        }
    }
}
