using ChatSimproAI.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.Text.RegularExpressions;

namespace ChatSimproAI.Application.Exporting;

public sealed class ConversationPdfExporter
{
    static ConversationPdfExporter()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public void ExportMessage(Message message, string filePath)
    {
        ArgumentNullException.ThrowIfNull(message);

        if (message.IsUser)
            throw new InvalidOperationException("Solo se pueden exportar respuestas del asistente.");

        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("La ruta del archivo no es válida.", nameof(filePath));

        string markdown = message.DisplayContent;
        if (string.IsNullOrWhiteSpace(markdown))
            throw new InvalidOperationException("La respuesta no contiene contenido para exportar.");

        Document.Create(document =>
        {
            document.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(1.8f, Unit.Centimetre);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(style => style
                    .FontFamily("Lato")
                    .FontSize(10)
                    .FontColor("#243447"));

                page.Header()
                    .PaddingBottom(12)
                    .Column(header =>
                    {
                        header.Item().Text("ChatSimproAI")
                            .FontSize(18).Bold().FontColor("#1677D2");
                        header.Item().PaddingTop(3).Text("Informe generado por el asistente")
                            .FontSize(9).FontColor("#64748B");
                        header.Item().PaddingTop(8).LineHorizontal(1).LineColor("#DCE5EF");
                    });

                page.Content().PaddingVertical(12).Column(content =>
                {
                    content.Spacing(7);

                    foreach (var part in message.RenderedParts)
                    {
                        switch (part.Type)
                        {
                            case MessagePartType.Table:
                                content.Item().Element(container => ComposeTable(container, part));
                                break;
                            case MessagePartType.Code:
                                content.Item().Element(container => ComposeCode(container, part));
                                break;
                            default:
                                content.Item().Element(container => ComposeMarkdown(container, part.Content));
                                break;
                        }
                    }
                });

                page.Footer()
                    .PaddingTop(8)
                    .BorderTop(1)
                    .BorderColor("#E2E8F0")
                    .Row(row =>
                    {
                        row.RelativeItem().Text($"Generado el {DateTime.Now:dd/MM/yyyy HH:mm}")
                            .FontSize(8).FontColor("#8493A5");
                        row.AutoItem().Text(text =>
                        {
                            text.Span("Página ").FontSize(8).FontColor("#8493A5");
                            text.CurrentPageNumber().FontSize(8).FontColor("#8493A5");
                            text.Span(" de ").FontSize(8).FontColor("#8493A5");
                            text.TotalPages().FontSize(8).FontColor("#8493A5");
                        });
                    });
            });
        }).GeneratePdf(filePath);
    }

    private static void ComposeMarkdown(IContainer container, string markdown)
    {
        var lines = markdown.Replace("\r\n", "\n").Split('\n');

        container.Column(column =>
        {
            column.Spacing(4);

            foreach (string rawLine in lines)
            {
                string line = rawLine.TrimEnd();
                string trimmed = line.Trim();

                if (string.IsNullOrWhiteSpace(trimmed))
                    continue;

                int headingLevel = 0;
                while (headingLevel < trimmed.Length && headingLevel < 6 && trimmed[headingLevel] == '#')
                    headingLevel++;

                if (headingLevel > 0 && headingLevel < trimmed.Length && char.IsWhiteSpace(trimmed[headingLevel]))
                {
                    string heading = trimmed[(headingLevel + 1)..].Trim();
                    float size = headingLevel switch { 1 => 17, 2 => 14, 3 => 12, _ => 11 };
                    column.Item()
     .PaddingTop(headingLevel == 1 ? 7 : 4)
     .Text(text =>
     {
         text.DefaultTextStyle(style => style
             .FontSize(size)
             .Bold()
             .FontColor("#174F7A"));

         AddInline(text, heading);
     });
                    continue;
                }

                if (trimmed.StartsWith(">"))
                {
                    string quote = trimmed.TrimStart('>').Trim();
                    column.Item().PaddingLeft(10).BorderLeft(2).BorderColor("#8CBCE8")
                       .Text(text =>
                       {
                           text.DefaultTextStyle(style => style
                               .Italic()
                               .FontColor("#536579"));

                           AddInline(text, quote);
                       });
                    continue;
                }

                bool bullet = Regex.IsMatch(trimmed, @"^[-*+]\s+");
                bool numbered = Regex.IsMatch(trimmed, @"^\d+[.)]\s+");
                if (bullet || numbered)
                {
                    string item = Regex.Replace(trimmed, bullet ? @"^[-*+]\s+" : @"^\d+[.)]\s+", "");
                    column.Item().PaddingLeft(12).Row(row =>
                    {
                        row.ConstantItem(16).Text(bullet ? "•" : "–").FontColor("#1677D2");
                        row.RelativeItem().Text(text => AddInline(text, item));
                    });
                    continue;
                }

                column.Item().Text(text => AddInline(text, trimmed));
            }
        });
    }

    private static void AddInline(TextDescriptor text, string value)
    {
        var matches = Regex.Matches(value,
            @"(\*\*.+?\*\*|__.+?__|\*[^*]+\*|_[^_]+_|\x60[^\x60]+\x60)");

        int position = 0;
        foreach (Match match in matches)
        {
            if (match.Index > position)
                text.Span(value[position..match.Index]);

            string token = match.Value;
            if (token.StartsWith("**") || token.StartsWith("__"))
                text.Span(token[2..^2]).Bold();
            else if (token.StartsWith("`"))
                text.Span(token[1..^1]).FontFamily("Lato").FontColor("#A33A24");
            else
                text.Span(token[1..^1]).Italic();

            position = match.Index + match.Length;
        }

        if (position < value.Length)
            text.Span(value[position..]);
    }

    private static void ComposeTable(IContainer container, MessagePart part)
    {
        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                for (int i = 0; i < part.Headers.Count; i++)
                    columns.RelativeColumn();
            });

            table.Header(header =>
            {
                foreach (string cell in part.Headers)
                {
                    header.Cell().Background("#174F7A").Padding(6)
                        .Text(cell).FontSize(8).Bold().FontColor(Colors.White);
                }
            });

            foreach (var row in part.Rows)
            {
                for (int i = 0; i < part.Headers.Count; i++)
                {
                    string cell = i < row.Count ? row[i] : string.Empty;
                    table.Cell().BorderBottom(1).BorderColor("#E2E8F0").Padding(6)
                        .Text(cell).FontSize(8).FontColor("#243447");
                }
            }
        });
    }

    private static void ComposeCode(IContainer container, MessagePart part)
    {
        container.Background("#111827").Padding(10).Column(column =>
        {
            column.Item().Text(string.IsNullOrWhiteSpace(part.Language) ? "código" : part.Language)
                .FontSize(8).Bold().FontColor("#93C5FD");
            column.Item().PaddingTop(5).Text(part.Content)
                .FontFamily("Lato").FontSize(8).FontColor("#E5E7EB");
        });
    }
}
