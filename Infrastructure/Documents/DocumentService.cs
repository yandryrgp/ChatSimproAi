
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using System.IO;
using UglyToad.PdfPig;

namespace ChatSimproAI.Services
{
    public class DocumentService
    {
        private static readonly string[] SupportedExtensions =
        {
            ".pdf",
            ".docx",
            ".txt"
        };

        public bool IsSupported(string filePath)
        {
            string extension = Path.GetExtension(filePath);

            return SupportedExtensions.Contains(
                extension,
                StringComparer.OrdinalIgnoreCase);
        }

        public async Task<string> ExtractTextAsync(
            string filePath,
            CancellationToken cancellationToken = default)
        {
            if (!File.Exists(filePath))
                throw new FileNotFoundException(
                    "No se encontró el documento.",
                    filePath);

            if (!IsSupported(filePath))
                throw new NotSupportedException(
                    "Formato de documento no compatible.");

            return await Task.Run(
                () => ExtractText(filePath),
                cancellationToken);
        }

        private string ExtractText(string filePath)
        {
            string extension = Path.GetExtension(filePath)
                .ToLowerInvariant();

            return extension switch
            {
                ".pdf" => ExtractPdf(filePath),
                ".docx" => ExtractDocx(filePath),
                ".txt" => File.ReadAllText(filePath),
                _ => throw new NotSupportedException(
                    "Formato no compatible.")
            };
        }

        private string ExtractPdf(string filePath)
        {
            using var document = PdfDocument.Open(filePath);

            var pages = new List<string>();

            foreach (var page in document.GetPages())
            {
                if (!string.IsNullOrWhiteSpace(page.Text))
                    pages.Add(page.Text);
            }

            return string.Join(
                Environment.NewLine,
                pages);
        }

        private string ExtractDocx(string filePath)
        {
            using var document = WordprocessingDocument.Open(
                filePath,
                false);

            var body = document.MainDocumentPart?
                .Document?
                .Body;

            if (body == null)
                return string.Empty;

            var paragraphs = body
                .Descendants<Paragraph>()
                .Select(p => p.InnerText.Trim())
                .Where(text => !string.IsNullOrWhiteSpace(text));

            return string.Join(
                Environment.NewLine,
                paragraphs);
        }
    }
}
