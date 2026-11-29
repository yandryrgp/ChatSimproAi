using System.Text;
using System.Text.RegularExpressions;
using ChatSimproAI.Core.Documents;

namespace ChatSimproAI.Application.Documents;

/// <summary>
/// Fragmenta Markdown respetando encabezados y límites de sección.
/// Los encabezados se repiten en cada fragmento para conservar el contexto semántico.
/// </summary>
public sealed class DocumentChunker
{
    public const int DefaultChunkSize = 1200;
    public const int DefaultOverlap = 180;

    private static readonly Regex HeadingPattern = new(@"^(#{1,6})\s+(.+?)\s*#*\s*$", RegexOptions.Compiled);
    private static readonly Regex PagePattern = new(@"^Página\s+(\d+)\s*$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public IReadOnlyList<DocumentChunk> CreateChunks(
        string documentId,
        string fileName,
        string text,
        int chunkSize = DefaultChunkSize,
        int overlap = DefaultOverlap)
    {
        if (string.IsNullOrWhiteSpace(text))
            return Array.Empty<DocumentChunk>();

        if (chunkSize < 200)
            throw new ArgumentOutOfRangeException(nameof(chunkSize), "El tamaño mínimo de fragmento es 200 caracteres.");

        if (overlap < 0 || overlap >= chunkSize)
            throw new ArgumentOutOfRangeException(nameof(overlap), "El solapamiento debe ser menor que el tamaño del fragmento.");

        string normalized = Normalize(text);
        var sections = ParseSections(normalized);
        var chunks = new List<DocumentChunk>();

        foreach (var section in sections)
        {
            string prefix = string.IsNullOrWhiteSpace(section.SectionPath)
                ? string.Empty
                : $"Sección: {section.SectionPath}\n";

            int contentBudget = Math.Max(200, chunkSize - prefix.Length);
            int start = 0;

            while (start < section.Content.Length)
            {
                int end = FindBoundary(section.Content, start, contentBudget);
                string body = section.Content[start..end].Trim();

                if (body.Length > 0)
                {
                    string content = prefix + body;
                    chunks.Add(new DocumentChunk(
                        documentId,
                        fileName,
                        chunks.Count + 1,
                        content,
                        section.StartCharacter + start,
                        section.StartCharacter + end,
                        section.PageNumber,
                        section.SectionPath));
                }

                if (end >= section.Content.Length)
                    break;

                start = Math.Max(start + 1, end - overlap);
            }
        }

        return chunks;
    }

    private static List<DocumentSection> ParseSections(string text)
    {
        var sections = new List<DocumentSection>();
        var headingStack = new List<(int Level, string Text)>();
        var body = new StringBuilder();
        string sectionPath = string.Empty;
        int sectionStart = 0;
        int currentOffset = 0;
        int? pageNumber = null;
        bool insideCodeFence = false;

        void FlushSection()
        {
            string content = body.ToString().Trim();
            if (content.Length > 0)
            {
                int leading = body.ToString().Length - body.ToString().TrimStart().Length;
                sections.Add(new DocumentSection(
                    content,
                    sectionStart + leading,
                    sectionPath,
                    pageNumber));
            }
            body.Clear();
        }

        foreach (string line in SplitLinesWithOffsets(text))
        {
            int lineStart = currentOffset;
            currentOffset += line.Length + 1;

            string trimmedLine = line.TrimStart();
            if (trimmedLine.StartsWith("```", StringComparison.Ordinal) ||
                trimmedLine.StartsWith("~~~", StringComparison.Ordinal))
            {
                if (body.Length == 0)
                    sectionStart = lineStart;

                body.Append(line).Append('\n');
                insideCodeFence = !insideCodeFence;
                continue;
            }

            Match heading = insideCodeFence
                ? Match.Empty
                : HeadingPattern.Match(line);
            if (heading.Success)
            {
                FlushSection();

                int level = heading.Groups[1].Value.Length;
                string title = heading.Groups[2].Value.Trim();
                Match pageMatch = PagePattern.Match(title);

                if (pageMatch.Success && int.TryParse(pageMatch.Groups[1].Value, out int parsedPage))
                {
                    pageNumber = parsedPage;
                    headingStack.Clear();
                    sectionPath = title;
                }
                else
                {
                    headingStack.RemoveAll(item => item.Level >= level);
                    headingStack.Add((level, title));
                    sectionPath = string.Join(" > ", headingStack.Select(item => item.Text));
                }

                sectionStart = lineStart;
                body.Append(line).Append('\n');
                continue;
            }

            if (body.Length == 0)
                sectionStart = lineStart;

            body.Append(line).Append('\n');
        }

        FlushSection();

        if (sections.Count == 0 && text.Length > 0)
            sections.Add(new DocumentSection(text, 0, string.Empty, pageNumber));

        return sections;
    }

    private static IEnumerable<string> SplitLinesWithOffsets(string text) =>
        text.Split('\n');

    private static int FindBoundary(string text, int start, int maxLength)
    {
        int end = Math.Min(start + maxLength, text.Length);
        if (end >= text.Length)
            return text.Length;

        int minimumBoundary = start + Math.Max(100, maxLength / 2);
        int newline = text.LastIndexOf('\n', end - 1, end - minimumBoundary);
        if (newline >= minimumBoundary)
            return newline + 1;

        int space = text.LastIndexOf(' ', end - 1, end - minimumBoundary);
        return space >= minimumBoundary ? space : end;
    }

    private static string Normalize(string text) =>
        text.Replace("\r\n", "\n")
            .Replace('\r', '\n')
            .Replace('\0', ' ')
            .Trim();

    private sealed record DocumentSection(
        string Content,
        int StartCharacter,
        string SectionPath,
        int? PageNumber);
}