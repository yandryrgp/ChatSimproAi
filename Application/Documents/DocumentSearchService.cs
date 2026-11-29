using ChatSimproAI.Core.Documents;
using ChatSimproAI.Models;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ChatSimproAI.Application.Documents;

/// <summary>
/// Recuperación local léxica de fragmentos. No requiere servicios externos ni embeddings.
/// </summary>
public sealed class DocumentSearchService
{
    private const int DefaultMaxResults = 6;
    private const int MaxContextCharacters = 9000;

    private static readonly HashSet<string> StopWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "a","al","algo","como","con","cual","cuando","de","del","desde","donde",
        "el","ella","en","es","esa","ese","eso","esta","este","esto","fue",
        "ha","hay","la","las","le","les","lo","los","mas","me","mi","muy",
        "no","o","para","pero","por","que","se","sin","sobre","su","sus",
        "te","tiene","un","una","uno","unos","unas","y","ya"
    };

    public IReadOnlyList<(string FileName, string Content)> Search(
        string question,
        IReadOnlyList<DocumentItem> documents,
        int maxResults = DefaultMaxResults)
    {
        if (string.IsNullOrWhiteSpace(question) || documents.Count == 0 || maxResults <= 0)
            return Array.Empty<(string, string)>();

        var queryTerms = Tokenize(question)
            .Where(term => term.Length > 1 && !StopWords.Contains(term))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (queryTerms.Length == 0)
            return Array.Empty<(string, string)>();

        var allChunks = documents
            .Where(document => document.Status == "Listo")
            .SelectMany(document => document.Chunks)
            .ToList();

        if (allChunks.Count == 0)
            return Array.Empty<(string, string)>();

        var documentFrequency = queryTerms.ToDictionary(
            term => term,
            term => allChunks.Count(chunk => Tokenize(chunk.Content).Contains(term, StringComparer.OrdinalIgnoreCase)),
            StringComparer.OrdinalIgnoreCase);

        var ranked = allChunks
            .Select(chunk => new
            {
                Chunk = chunk,
                Score = Score(chunk, queryTerms, documentFrequency, allChunks.Count, question)
            })
            .Where(item => item.Score > 0)
            .OrderByDescending(item => item.Score)
            .ThenBy(item => item.Chunk.FileName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        bool summarizeCollection = IsCollectionSummaryQuestion(question);
        int resultLimit = summarizeCollection
            ? Math.Max(maxResults, documents.Count(document => document.Status == "Listo"))
            : maxResults;

        var scored = ranked.Take(resultLimit).ToList();

        if (summarizeCollection)
        {
            var bestPerDocument = ranked
                .GroupBy(item => item.Chunk.DocumentId, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.First())
                .ToList();
            var representedIds = bestPerDocument
                .Select(item => item.Chunk.DocumentId)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var firstChunkFromMissingDocuments = allChunks
                .Where(chunk => !representedIds.Contains(chunk.DocumentId))
                .GroupBy(chunk => chunk.DocumentId, StringComparer.OrdinalIgnoreCase)
                .Select(group => new
                {
                    Chunk = group.OrderBy(chunk => chunk.Index).First(),
                    Score = 0d
                });

            scored = bestPerDocument
                .Concat(firstChunkFromMissingDocuments)
                .Take(resultLimit)
                .ToList();
        }
        // Para solicitudes generales como resumir o explicar el documento,
        // devolver el inicio del material en lugar de un contexto vacío.
        if (scored.Count == 0)
        {
            scored = allChunks
                .OrderBy(chunk => chunk.FileName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(chunk => chunk.Index)
                .Take(Math.Min(3, maxResults))
                .Select(chunk => new { Chunk = chunk, Score = 0d })
                .ToList();
        }

        var results = new List<(string FileName, string Content)>();
        int usedCharacters = 0;

        foreach (var item in scored)
        {
            string content = item.Chunk.Content;
            if (usedCharacters + content.Length > MaxContextCharacters)
            {
                int remaining = MaxContextCharacters - usedCharacters;
                if (remaining < 250)
                    break;
                content = content[..remaining];
            }

            string source = item.Chunk.PageNumber is int page
                ? $"{item.Chunk.FileName} · página {page}"
                : $"{item.Chunk.FileName} · fragmento {item.Chunk.Index}";

            if (!string.IsNullOrWhiteSpace(item.Chunk.SectionPath))
                source += $" · {item.Chunk.SectionPath}";

            results.Add((source, content));
            usedCharacters += content.Length;
            if (usedCharacters >= MaxContextCharacters)
                break;
        }

        return results;
    }

    private static bool IsCollectionSummaryQuestion(string question)
    {
        string normalized = Normalize(question);
        return normalized.Contains("resumen", StringComparison.Ordinal) ||
               normalized.Contains("resume", StringComparison.Ordinal) ||
               normalized.Contains("sintetiza", StringComparison.Ordinal) ||
               normalized.Contains("todos los documentos", StringComparison.Ordinal) ||
               normalized.Contains("documentos cargados", StringComparison.Ordinal) ||
               normalized.Contains("archivos cargados", StringComparison.Ordinal);
    }

    private static double Score(
        DocumentChunk chunk,
        IReadOnlyList<string> queryTerms,
        IReadOnlyDictionary<string, int> documentFrequency,
        int totalChunks,
        string originalQuestion)
    {
        string[] tokens = Tokenize(chunk.Content).ToArray();
        if (tokens.Length == 0)
            return 0;

        var frequencies = tokens
            .GroupBy(token => token, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.OrdinalIgnoreCase);

        double score = 0;
        foreach (string term in queryTerms)
        {
            if (!frequencies.TryGetValue(term, out int frequency))
                continue;

            int df = documentFrequency[term];
            double inverseFrequency = Math.Log(1 + (totalChunks - df + 0.5) / (df + 0.5));
            double termFrequency = (frequency * 2.2) / (frequency + 1.2 * (0.25 + 0.75 * tokens.Length / 350.0));
            score += inverseFrequency * termFrequency;
        }

        string normalizedQuestion = Normalize(originalQuestion);
        string normalizedContent = Normalize(chunk.Content);
        if (normalizedQuestion.Length >= 8 &&
            normalizedContent.Contains(normalizedQuestion, StringComparison.Ordinal))
        {
            score += 4;
        }

        return score;
    }

    private static string[] Tokenize(string value)
    {
        string normalized = Normalize(value);
        return Regex.Matches(normalized, @"[\p{L}\p{N}_]{2,}")
            .Select(match => match.Value)
            .ToArray();
    }

    private static string Normalize(string value)
    {
        string decomposed = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (char character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
                builder.Append(char.ToLowerInvariant(character));
        }
        return builder.ToString().Normalize(NormalizationForm.FormC);
    }
}
