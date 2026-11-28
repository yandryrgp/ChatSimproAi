using ChatSimproAI.Core.Documents;

namespace ChatSimproAI.Application.Documents;

/// <summary>
/// Divide el texto extraído en fragmentos de tamaño acotado y con solapamiento.
/// Intenta respetar los límites de palabras para no cortar frases innecesariamente.
/// </summary>
public sealed class DocumentChunker
{
    public const int DefaultChunkSize = 1200;
    public const int DefaultOverlap = 180;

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
        var chunks = new List<DocumentChunk>();
        int start = 0;

        while (start < normalized.Length)
        {
            int end = Math.Min(start + chunkSize, normalized.Length);

            if (end < normalized.Length)
            {
                int minimumBoundary = start + (chunkSize / 2);
                int boundary = normalized.LastIndexOf(' ', end - 1, end - minimumBoundary);
                if (boundary > minimumBoundary)
                    end = boundary;
            }

            string content = normalized[start..end].Trim();
            if (content.Length > 0)
            {
                int leadingWhitespace = normalized[start..end].Length -
                    normalized[start..end].TrimStart().Length;
                int actualStart = start + leadingWhitespace;

                chunks.Add(new DocumentChunk(
                    documentId,
                    fileName,
                    chunks.Count + 1,
                    content,
                    actualStart,
                    Math.Min(normalized.Length, actualStart + content.Length)));
            }

            if (end >= normalized.Length)
                break;

            int nextStart = Math.Max(start + 1, end - overlap);
            start = nextStart;
        }

        return chunks;
    }

    private static string Normalize(string text)
    {
        return text
            .Replace("\r\n", "\n")
            .Replace('\r', '\n')
            .Replace('\0', ' ')
            .Trim();
    }
}
