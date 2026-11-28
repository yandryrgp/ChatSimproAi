using System.IO;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using System.IO;
using System.Text;
using UglyToad.PdfPig;

namespace ChatSimproAI.Services;

public sealed class DocumentService
{
    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".docx", ".txt"
    };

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

    public async Task<string> ExtractTextAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("La ruta del documento está vacía.", nameof(filePath));

        if (!File.Exists(filePath))
            throw new FileNotFoundException("No se encontró el documento.", filePath);

        if (!IsSupported(filePath))
            throw new NotSupportedException($"El formato '{Path.GetExtension(filePath)}' no es compatible.");

        return await Task.Run(
            () => ExtractText(filePath, cancellationToken),
            cancellationToken);
    }

    private static string ExtractText(string filePath, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Path.GetExtension(filePath).ToLowerInvariant() switch
        {
            ".pdf" => ExtractPdf(filePath, cancellationToken),
            ".docx" => ExtractDocx(filePath, cancellationToken),
            ".txt" => ReadTextFile(filePath),
            _ => throw new NotSupportedException("Formato de documento no compatible.")
        };
    }

    private static string ExtractPdf(string filePath, CancellationToken cancellationToken)
    {
        using var document = PdfDocument.Open(filePath);
        var output = new StringBuilder();
        int pageNumber = 0;

        foreach (var page in document.GetPages())
        {
            cancellationToken.ThrowIfCancellationRequested();
            pageNumber++;

            if (string.IsNullOrWhiteSpace(page.Text))
                continue;

            if (output.Length > 0)
                output.AppendLine().AppendLine();

            output.AppendLine($"[Página {pageNumber}]");
            output.Append(page.Text.Trim());
        }

        return output.ToString();
    }

    private static string ExtractDocx(string filePath, CancellationToken cancellationToken)
    {
        using var document = WordprocessingDocument.Open(filePath, false);
        var body = document.MainDocumentPart?.Document?.Body;

        if (body is null)
            return string.Empty;

        var output = new StringBuilder();

        // Recorrer los elementos en su orden original para no perder las tablas
        // ni alterar su posición respecto a los párrafos.
        foreach (var element in body.ChildElements)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (element is Paragraph paragraph)
            {
                AppendBlock(output, paragraph.InnerText.Trim());
            }
            else if (element is DocumentFormat.OpenXml.Wordprocessing.Table table)
            {
                foreach (var row in table.Elements<TableRow>())
                {
                    var cells = row.Elements<TableCell>()
                        .Select(cell => string.Join(" ", cell.Descendants<Paragraph>()
                            .Select(p => p.InnerText.Trim())
                            .Where(text => !string.IsNullOrWhiteSpace(text))));

                    AppendBlock(output, string.Join(" | ", cells));
                }
            }
        }

        return output.ToString();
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
