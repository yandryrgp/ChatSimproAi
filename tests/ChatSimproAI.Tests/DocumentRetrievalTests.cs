using ChatSimproAI.Application.Documents;
using ChatSimproAI.Core.Documents;
using ChatSimproAI.Models;

namespace ChatSimproAI.Tests;

public class DocumentRetrievalTests
{
    [Fact]
    public void ChunkerSplitsLongTextAndKeepsOverlap()
    {
        string paragraph = string.Join(" ", Enumerable.Repeat(
            "La calibración del sistema requiere comprobar los sensores y registrar los resultados.",
            35));
        var chunker = new DocumentChunker();

        var chunks = chunker.CreateChunks("doc-1", "manual.txt", paragraph, 500, 80);

        Assert.True(chunks.Count > 1);
        Assert.All(chunks, chunk => Assert.InRange(chunk.Content.Length, 1, 500));
        Assert.All(chunks, chunk => Assert.Equal("manual.txt", chunk.FileName));
    }

    [Fact]
    public void SearchReturnsChunksRelatedToQuestion()
    {
        var chunker = new DocumentChunker();
        var document = new DocumentItem
        {
            Id = "doc-1",
            FileName = "manual.txt",
            Status = "Listo",
            Content = "La calibración de los sensores se realiza antes de iniciar el simulador. " +
                      "El mantenimiento del motor debe realizarse cada cien horas de operación."
        };
        document.Chunks = chunker.CreateChunks(
            document.Id,
            document.FileName,
            document.Content,
            300,
            40).ToList();

        var search = new DocumentSearchService();
        var results = search.Search("¿Cómo se realiza la calibración de los sensores?", new[] { document });

        Assert.NotEmpty(results);
        Assert.Contains(results, result => result.Content.Contains("calibración", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void SearchFallsBackToBeginningForBroadSummaryQuestion()
    {
        var document = new DocumentItem
        {
            Id = "doc-2",
            FileName = "informe.txt",
            Status = "Listo",
            Content = "Introducción general del informe. Resultados y conclusiones del estudio."
        };
        document.Chunks = new DocumentChunker()
            .CreateChunks(document.Id, document.FileName, document.Content)
            .ToList();

        var results = new DocumentSearchService().Search("Resume el documento", new[] { document });

        Assert.NotEmpty(results);
        Assert.Contains("Introducción", results[0].Content);
    }

    [Fact]
    public void CollectionSummaryIncludesARepresentativeChunkFromEveryLoadedDocument()
    {
        var chunker = new DocumentChunker();
        var documents = Enumerable.Range(1, 7).Select(index =>
        {
            var document = new DocumentItem
            {
                Id = $"doc-{index}",
                FileName = index == 7 ? "manual.pdf" : $"documento-{index}.docx",
                Status = "Listo",
                Content = $"Contenido exclusivo del archivo {index}. Tema general y conclusiones."
            };
            document.Chunks = chunker.CreateChunks(
                document.Id,
                document.FileName,
                document.Content).ToList();
            return document;
        }).ToList();

        var results = new DocumentSearchService().Search(
            "Hazme un resumen de todos los documentos cargados",
            documents);

        Assert.Equal(7, results.Select(result => result.FileName).Distinct().Count());
        Assert.Contains(results, result => result.FileName.Contains("manual.pdf", StringComparison.OrdinalIgnoreCase));
    }
}
