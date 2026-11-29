using System.Text;
using System.Text.RegularExpressions;

namespace ChatSimproAI.Application.Documents;

/// <summary>
/// Normaliza el Markdown extraído sin inventar títulos ni alterar el contenido semántico.
/// </summary>
public sealed class DocumentMarkdownConverter
{
    public string Normalize(string markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
            return string.Empty;

        string normalized = markdown
            .Replace("\r\n", "\n")
            .Replace('\r', '\n')
            .Replace('\0', ' ')
            .Normalize(NormalizationForm.FormC);

        var lines = normalized.Split('\n');
        var output = new StringBuilder(normalized.Length);
        int consecutiveBlankLines = 0;

        foreach (string rawLine in lines)
        {
            string line = rawLine.TrimEnd();
            if (string.IsNullOrWhiteSpace(line))
            {
                consecutiveBlankLines++;
                if (consecutiveBlankLines <= 2 && output.Length > 0)
                    output.AppendLine();
                continue;
            }

            consecutiveBlankLines = 0;
            output.AppendLine(line);
        }

        return output.ToString().Trim();
    }

    public static string EscapeTableCell(string value) =>
        Regex.Replace(value.Replace("\r", " ").Replace("\n", " "), @"\s+", " ")
            .Replace("|", "\\|")
            .Trim();
}