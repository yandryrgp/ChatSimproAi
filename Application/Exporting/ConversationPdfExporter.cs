using ChatSimproAI.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ChatSimproAI.Application.Exporting;

public sealed class ConversationPdfExporter
{
    static ConversationPdfExporter()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public void Export(IReadOnlyCollection<Message> messages, string filePath)
    {
        ArgumentNullException.ThrowIfNull(messages);

        if (messages.Count == 0)
            throw new InvalidOperationException("No hay mensajes para exportar.");

        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("La ruta del archivo no es válida.", nameof(filePath));

        var conversation = messages.ToList();
        DateTime exportedAt = DateTime.Now;

        Document.Create(document =>
        {
            document.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(1.7f, Unit.Centimetre);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(style => style
                    .FontFamily("Arial")
                    .FontSize(10)
                    .FontColor("#243447"));

                page.Header()
                    .PaddingBottom(12)
                    .Column(header =>
                    {
                        header.Item()
                            .Text("ChatSimproAI")
                            .FontSize(19)
                            .Bold()
                            .FontColor("#1677D2");

                        header.Item()
                            .PaddingTop(3)
                            .Text("Historial de conversación")
                            .FontSize(10)
                            .FontColor("#64748B");

                        header.Item()
                            .PaddingTop(8)
                            .LineHorizontal(1)
                            .LineColor("#DCE5EF");
                    });

                page.Content()
                    .PaddingVertical(12)
                    .Column(content =>
                    {
                        content.Spacing(12);

                        foreach (var message in conversation)
                            content.Item().Element(container => ComposeMessage(container, message));
                    });

                page.Footer()
                    .PaddingTop(8)
                    .BorderTop(1)
                    .BorderColor("#E2E8F0")
                    .Row(row =>
                    {
                        row.RelativeItem()
                            .Text($"Exportado el {exportedAt:dd/MM/yyyy HH:mm}")
                            .FontSize(8)
                            .FontColor("#8493A5");

                        row.AutoItem()
                            .Text(text =>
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

    private static void ComposeMessage(IContainer container, Message message)
    {
        bool isUser = message.IsUser;
        string role = isUser ? "TÚ" : "CHATSIMPROAI";
        string body = string.IsNullOrWhiteSpace(message.DisplayContent)
            ? "(Mensaje vacío)"
            : message.DisplayContent;

        container
            .Border(1)
            .BorderColor(isUser ? "#CFE0F5" : "#E2E8F0")
            .Background(isUser ? "#F1F7FE" : "#FFFFFF")
            .Padding(12)
            .Column(column =>
            {
                column.Item().Row(row =>
                {
                    row.RelativeItem()
                        .Text(role)
                        .FontSize(9)
                        .Bold()
                        .FontColor(isUser ? "#145A91" : "#1677D2");

                    row.AutoItem()
                        .Text(message.Timestamp.ToString("dd/MM/yyyy HH:mm"))
                        .FontSize(8)
                        .FontColor("#8493A5");
                });

                column.Item()
                    .PaddingTop(7)
                    .Text(body)
                    .FontFamily("Arial")
                    .FontSize(9.5f)
                    .FontColor("#243447")
                    .LineHeight(1.35f);
            });
    }
}
