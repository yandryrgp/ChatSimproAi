using System.IO;
using System.Text;
using ChatSimproAI.Application.Documents;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using UglyToad.PdfPig;

namespace ChatSimproAI.Services;

public sealed class DocumentService
{
    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".docx", ".txt"
    };

    private readonly DocumentMarkdownConverter _markdownConverter;

    public DocumentService(DocumentMarkdownConverter markdownConverter)
    {
        _markdownConverter = markdownConverter ?? throw new ArgumentNullException(nameof(markdownConverter));
    }

    public bool IsSupported(string filePath) =>
        SupportedExtensions.Contains(Path.GetExtension(filePath));

    public IReadOnlyList<string> GetSupportedFiles(string folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath))
            throw new ArgumentException("La ruta de la carpeta está vacía.", nameof(folderPath));

        if (!Directory.Exists(folderPath))
            throw new DirectoryNotFoundException($"No existe la carpeta: {folderPath}");

        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint
        };

        return Directory.EnumerateFiles(folderPath, "*", options)
            .Where(IsSupported)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public async Task<string> ExtractMarkdownAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("La ruta del documento está vacía.", nameof(filePath));

        if (!File.Exists(filePath))
            throw new FileNotFoundException("No se encontró el documento.", filePath);

        if (!IsSupported(filePath))
            throw new NotSupportedException($"El formato '{Path.GetExtension(filePath)}' no es compatible.");

        string markdown = await Task.Run(
            () => ExtractMarkdown(filePath, cancellationToken),
            cancellationToken);

        return _markdownConverter.Normalize(markdown);
    }

    // Se conserva el método anterior para no romper consumidores existentes.
    public Task<string> ExtractTextAsync(
        string filePath,
        CancellationToken cancellationToken = default) =>
        ExtractMarkdownAsync(filePath, cancellationToken);

    private static string ExtractMarkdown(string filePath, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Path.GetExtension(filePath).ToLowerInvariant() switch
        {
            ".pdf" => ExtractPdfMarkdown(filePath, cancellationToken),
            ".docx" => ExtractDocxMarkdown(filePath, cancellationToken),
            ".txt" => ReadTextFile(filePath),
            _ => throw new NotSupportedException("Formato de documento no compatible.")
        };
    }

    private static string ExtractPdfMarkdown(string filePath, CancellationToken cancellationToken)
    {
        using var document = PdfDocument.Open(filePath);
        var output = new StringBuilder();
        int pageNumber = 0;

        foreach (var page in document.GetPages())
        {
            cancellationToken.ThrowIfCancellationRequested();
            pageNumber++;

            string pageText = page.Text?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(pageText))
                continue;

            if (output.Length > 0)
                output.AppendLine().AppendLine();

            output.AppendLine($"## Página {pageNumber}");
            output.AppendLine();
            output.Append(pageText);
        }

        return output.ToString();
    }

    private static string ExtractDocxMarkdown(string filePath, CancellationToken cancellationToken)
    {
        using var document = WordprocessingDocument.Open(filePath, false);
        var body = document.MainDocumentPart?.Document?.Body;

        if (body is null)
            return string.Empty;

        var output = new StringBuilder();

        // Mantiene el orden original de párrafos y tablas del documento.
        foreach (var element in body.ChildElements)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (element is Paragraph paragraph)
            {
                string text = paragraph.InnerText.Trim();
                if (text.Length == 0)
                    continue;

                int headingLevel = GetHeadingLevel(paragraph);
                AppendBlock(output, headingLevel > 0
                    ? $"{new string('#', headingLevel)} {text}"
                    : text);
            }
            else if (element is DocumentFormat.OpenXml.Wordprocessing.Table table)
            {
                AppendMarkdownTable(output, table);
            }
        }

        return output.ToString();
    }

    private static int GetHeadingLevel(Paragraph paragraph)
    {
        string styleId = paragraph.ParagraphProperties?.ParagraphStyleId?.Val?.Value ?? string.Empty;
        string normalized = styleId.Replace(" ", string.Empty).ToLowerInvariant();

        if (normalized.StartsWith("heading", StringComparison.Ordinal) &&
            int.TryParse(normalized["heading".Length..], out int level))
            return Math.Clamp(level, 1, 6);

        if (normalized.StartsWith("titulo", StringComparison.Ordinal) &&
            int.TryParse(normalized["titulo".Length..], out level))
            return Math.Clamp(level, 1, 6);

        return 0;
    }

    private static void AppendMarkdownTable(
        StringBuilder output,
        DocumentFormat.OpenXml.Wordprocessing.Table table)
    {
        var rows = table.Elements<TableRow>()
            .Select(row => row.Elements<TableCell>()
                .Select(cell => DocumentMarkdownConverter.EscapeTableCell(
                    string.Join(" ", cell.Descendants<Paragraph>()
                        .Select(paragraph => paragraph.InnerText.Trim())
                        .Where(text => !string.IsNullOrWhiteSpace(text)))))
                .ToArray())
            .Where(cells => cells.Length > 0)
            .ToList();

        if (rows.Count == 0)
            return;

        int columnCount = rows.Max(row => row.Length);
        if (output.Length > 0)
            output.AppendLine().AppendLine();

        for (int rowIndex = 0; rowIndex < rows.Count; rowIndex++)
        {
            var cells = Enumerable.Range(0, columnCount)
                .Select(index => index < rows[rowIndex].Length ? rows[rowIndex][index] : string.Empty);
            output.Append("| ").Append(string.Join(" | ", cells)).AppendLine(" |");

            if (rowIndex == 0)
                output.Append("| ").Append(string.Join(" | ", Enumerable.Repeat("---", columnCount))).AppendLine(" |");
        }
    }

    private static string ReadTextFile(string filePath)
    {
        using var reader = new StreamReader(filePath, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }

    private static void AppendBlock(StringBuilder output, string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return;

        if (output.Length > 0)
            output.AppendLine().AppendLine();

        output.Append(value);
    }
}