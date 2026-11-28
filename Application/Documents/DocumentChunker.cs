using System.Text;
using ChatSimproAI.Core.Documents;

namespace ChatSimproAI.Application.Documents;

/// <summary>
/// Divide el texto extraído en fragmentos con límites aproximados y solapamiento.
/// Mantiene los párrafos completos siempre que sea posible.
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
        var paragraphs = normalized.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var chunks = new List<DocumentChunk>();
        var current = new StringBuilder();
        int chunkStart = 0;
        int cursor = 0;

        void Flush()
        {
            string content = current.ToString().Trim();
            if (content.Length > 0)
            {
                int start = Math.Max(0, chunkStart);
                chunks.Add(new DocumentChunk(
                    documentId,
                    fileName,
                    chunks.Count + 1,
                    content,
                    start,
                    Math.Min(normalized.Length, start + content.Length)));
            }
            current.Clear();
        }

        foreach (string paragraph in paragraphs)
        {
            string remaining = paragraph;
            while (remaining.Length > 0)
            {
                int available = chunkSize - current.Length - (current.Length > 0 ? 2 : 0);
                if (available <= 0)
                {
                    Flush();
                    int overlapStart = Math.Max(0, cursor - overlap);
                    string previous = normalized.Substring(overlapStart, cursor - overlapStart);
                    string carry = previous.Length > overlap ? previous[^overlap..] : previous;
                    current.Append(carry);
                    chunkStart = overlapStart;
                    available = chunkSize - current.Length;
                }

                if (remaining.Length <= available)
                {
                    if (current.Length > 0)
                        current.AppendLine().AppendLine();
                    else
                        chunkStart = Math.Max(0, cursor);

                    current.Append(remaining);
                    cursor += remaining.Length + 1;
                    remaining = string.Empty;
                }
                else
                {
                    int take = available;
                    int boundary = remaining.LastIndexOf(' ', Math.Min(available, remaining.Length - 1), Math.Min(160, available));
                    if (boundary > available / 2)
                        take = boundary;

                    string segment = remaining[..take].Trim();
                    if (segment.Length == 0)
                        segment = remaining[..take];

                    if (current.Length > 0)
                        current.AppendLine().AppendLine();
                    else
                        chunkStart = Math.Max(0, cursor);

                    current.Append(segment);
                    cursor += segment.Length;
                    remaining = remaining[take..].TrimStart();
                    Flush();

                    int overlapLength = Math.Min(overlap, segment.Length);
                    string carry = segment[^overlapLength..];
                    current.Append(carry);
                    chunkStart = Math.Max(0, cursor - overlapLength);
                }
            }
        }

        Flush();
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
