using System.ComponentModel;
using System.Text;
using System.Text.RegularExpressions;

namespace ChatSimproAI.Models
{
    public class Message : INotifyPropertyChanged
    {
        public string Role { get; set; } = "user";

        public string Content { get; set; } = string.Empty;

        // Texto presentado en la burbuja. Content conserva intactos los comandos
        // para que el procesamiento interno siga funcionando igual.
        private string? _displayContent;

        public string DisplayContent
        {
            get => _displayContent ?? Content;
            set
            {
                if (_displayContent == value)
                    return;

                _displayContent = value;
                OnPropertyChanged(nameof(DisplayContent));
                OnPropertyChanged(nameof(HasCode));
                OnPropertyChanged(nameof(HasMarkdown));
                OnPropertyChanged(nameof(RenderedContent));
                OnPropertyChanged(nameof(RenderedParts));
            }
        }

        public DateTime Timestamp { get; set; } = DateTime.Now;

        private bool _isLatestAssistant;

        public bool IsLatestAssistant
        {
            get => _isLatestAssistant;
            set
            {
                if (_isLatestAssistant == value)
                    return;

                _isLatestAssistant = value;
                OnPropertyChanged(nameof(IsLatestAssistant));
            }
        }

        public bool IsUser => Role == "user";

        public string DisplayRole =>
            Role == "user" ? "Tú" : "Simpro Nexus AI";

        public string MarkdownTheme => IsUser ? "Dark" : "Light";

        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(
                this,
                new PropertyChangedEventArgs(propertyName));
        }

        private static readonly Regex CodeFenceRegex = new(
            @"^\s*(```|~~~)",
            RegexOptions.Multiline);

        public List<string> UsedSkills { get; set; } = new();

        public bool HasUsedSkills => UsedSkills.Count > 0;

        private static readonly Regex CodePattern = new(
            @"(^\s*(using\s+[\w.]+;|namespace\s+[\w.]+|public\s+(class|static|async|void|int|string)|private\s+(class|static|async|void|int|string)|var\s+\w+\s*=|return\s+.+;))|" +
            @"(^\s*(SELECT|INSERT\s+INTO|UPDATE\s+\w+\s+SET|DELETE\s+FROM|CREATE\s+TABLE|ALTER\s+TABLE)\b)|" +
            @"(^\s*(def\s+\w+\s*\(|class\s+\w+|import\s+\w+|from\s+\w+\s+import)\b)|" +
            @"(^\s*(function\s+\w+\s*\(|const\s+\w+\s*=|let\s+\w+\s*=|console\.log\s*\())|" +
            @"(^\s*[\{\}\[\]]\s*[,;]?$)|" +
            @"(=>|==|!=|<=|>=|\+\+|--|&&|\|\|)",
            RegexOptions.Multiline | RegexOptions.IgnoreCase);

        private static readonly Regex SingleLineCodeRegex = new(
            @"^(Console\.Write(Line)?|Debug\.Log|print|console\.log|return|SELECT)\b.+[;)]?$",
            RegexOptions.IgnoreCase);

        private static readonly Regex TableSeparatorRegex = new(
            @"^:?-{3,}:?$");

        public bool HasCode
        {
            get
            {
                if (string.IsNullOrWhiteSpace(DisplayContent))
                    return false;

                if (CodeFenceRegex.IsMatch(DisplayContent))
                    return true;

                string[] lines = DisplayContent.Split(
                    '\n',
                    StringSplitOptions.RemoveEmptyEntries);

                if (lines.Length >= 2 &&
                    CodePattern.IsMatch(DisplayContent))
                {
                    return true;
                }

                return SingleLineCodeRegex.IsMatch(DisplayContent.Trim());
            }
        }

        public bool HasMarkdown
        {
            get
            {
                if (string.IsNullOrWhiteSpace(DisplayContent))
                    return false;

                if (HasCode)
                    return true;

                return Regex.IsMatch(
                    DisplayContent,
                    @"(^\s{0,3}#{1,6}\s)|" +
                    @"(```|~~~)|" +
                    @"(\*\*[^\*]+\*\*)|" +
                    @"(__[^_]+__)|" +
                    @"(^\s*[-*+]\s)|" +
                    @"(^\s*\d+\.\s)|" +
                    @"(^\s*>\s)|" +
                    @"(\|.*\|)|" +
                    @"(\[[^\]]+\]\([^)]+\))",
                    RegexOptions.Multiline);
            }
        }

        public string RenderedContent
        {
            get
            {
                if (!HasCode || CodeFenceRegex.IsMatch(DisplayContent))
                    return DisplayContent;

                string language = DetectLanguage(DisplayContent);

                return $"```{language}\n{DisplayContent}\n```";
            }
        }

        // Divide el mensaje en bloques Markdown y tablas.

        public List<MessagePart> RenderedParts
        {
            get
            {
                var parts = new List<MessagePart>();

                if (string.IsNullOrWhiteSpace(DisplayContent))
                    return parts;

                string[] lines = DisplayContent
                    .Replace("\r\n", "\n")
                    .Split('\n');

                var markdown = new StringBuilder();

                int i = 0;
                bool insideCodeFence = false;

                while (i < lines.Length)
                {
                    string line = lines[i];
                    string trimmed = line.Trim();

                    // Los bloques cercados se representan como componentes de código independientes.
                    if (trimmed.StartsWith("```") || trimmed.StartsWith("~~~"))
                    {
                        string fence = trimmed.StartsWith("```") ? "```" : "~~~";
                        string language = trimmed.Substring(3).Trim();
                        var code = new StringBuilder();
                        i++;

                        while (i < lines.Length && !lines[i].Trim().StartsWith(fence))
                        {
                            code.AppendLine(lines[i]);
                            i++;
                        }

                        if (i < lines.Length)
                            i++;

                        AddMarkdownPart(parts, markdown.ToString());
                        markdown.Clear();

                        string codeContent = code.ToString().TrimEnd();
                        if (!string.IsNullOrWhiteSpace(codeContent))
                        {
                            parts.Add(new MessagePart
                            {
                                Type = MessagePartType.Code,
                                Language = string.IsNullOrWhiteSpace(language)
                                    ? DetectLanguage(codeContent)
                                    : language,
                                Content = codeContent
                            });
                        }

                        continue;
                    }

                    // Detectar el comienzo de código sin delimitadores.
                    if (IsCodeStartLine(line))
                    {
                        AddMarkdownPart(parts, markdown.ToString());
                        markdown.Clear();

                        var code = new StringBuilder();

                        int start = i;

                        while (i < lines.Length)
                        {
                            string current = lines[i];

                            if (current.Trim().StartsWith("```") ||
                                current.Trim().StartsWith("~~~"))
                                break;

                            if (i > start &&
                                !IsCodeContinuationLine(current))
                            {
                                break;
                            }

                            code.AppendLine(current);
                            i++;
                        }

                        string codeContent = code.ToString().TrimEnd();

                        if (!string.IsNullOrWhiteSpace(codeContent))
                        {
                            string language = DetectLanguage(codeContent);

                            parts.Add(new MessagePart
                            {
                                Type = MessagePartType.Code,
                                Language = language,
                                Content = codeContent
                            });
                        }

                        continue;
                    }

                    // Detectar tablas fuera de los bloques de código.
                    if (TryParseTableStart(lines, i, out var headers))
                    {
                        AddMarkdownPart(parts, markdown.ToString());
                        markdown.Clear();

                        var tablePart = new MessagePart
                        {
                            Type = MessagePartType.Table,
                            Headers = headers
                        };

                        i += 2;

                        while (i < lines.Length &&
                               !string.IsNullOrWhiteSpace(lines[i]) &&
                               TryParseTableRow(lines[i], out var cells))
                        {
                            while (cells.Count < headers.Count)
                                cells.Add(string.Empty);

                            if (cells.Count > headers.Count)
                            {
                                cells.RemoveRange(
                                    headers.Count,
                                    cells.Count - headers.Count);
                            }

                            tablePart.Rows.Add(cells);
                            i++;
                        }

                        parts.Add(tablePart);
                        continue;
                    }

                    markdown.AppendLine(line);
                    i++;
                }

                AddMarkdownPart(parts, markdown.ToString());

                return parts;
            }
        }

        private static bool IsCodeStartLine(string line)
        {
            if (string.IsNullOrWhiteSpace(line))
                return false;

            // Las filas con delimitadores dobles pertenecen a tablas Markdown,
            // no deben clasificarse como código por el operador lógico OR.
            string trimmed = line.Trim();
            if (trimmed.StartsWith("||", StringComparison.Ordinal) &&
                trimmed.EndsWith("||", StringComparison.Ordinal))
                return false;

            return CodePattern.IsMatch(line) ||
                   SingleLineCodeRegex.IsMatch(trimmed);
        }

        private static bool IsCodeContinuationLine(string line)
        {
            if (string.IsNullOrWhiteSpace(line))
                return true;

            string trimmed = line.Trim();

            // Líneas estructurales habituales.
            if (Regex.IsMatch(
                trimmed,
                @"^(\{|\}|\);|;|\)|\(|\]|,|=>|else\b|catch\b|finally\b|if\b|return\b|throw\b|var\b|public\b|private\b|protected\b|internal\b|await\b|using\b|Console\.|Debug\.)"))
                return true;

            // Líneas indentadas dentro de un bloque de código.
            if (char.IsWhiteSpace(line[0]))
                return true;

            // Continuaciones de expresiones.
            return Regex.IsMatch(
                trimmed,
                @"(=>|==|!=|<=|>=|\+\+|--|&&|\|\||[=;{}(),])$");
        }


        private static void AddMarkdownPart(List<MessagePart> parts, string content)
        {
            if (string.IsNullOrWhiteSpace(content))
                return;

            // Eliminar saltos de línea sobrantes al inicio y al final.
            string cleaned = content.Trim();

            if (string.IsNullOrWhiteSpace(cleaned))
                return;

            parts.Add(new MessagePart
            {
                Type = MessagePartType.Markdown,
                Content = FormatMarkdownSegment(cleaned)
            });
        }

        private static string FormatMarkdownSegment(string content)
        {
            return content;
        }

        private static bool TryParseTableStart(string[] lines, int index, out List<string> headers)
        {
            headers = new List<string>();

            if (index + 1 >= lines.Length)
                return false;

            if (!TryParseTableRow(lines[index], out headers))
                return false;

            if (!TryParseTableRow(lines[index + 1], out var separators))
                return false;

            if (headers.Count != separators.Count || headers.Count < 2)
                return false;

            foreach (string separator in separators)
            {
                if (!TableSeparatorRegex.IsMatch(separator))
                {
                    headers.Clear();
                    return false;
                }
            }

            return true;
        }

        private static bool TryParseTableRow(string line, out List<string> cells)
        {
            cells = new List<string>();

            if (string.IsNullOrWhiteSpace(line) ||
                !line.Contains('|'))
                return false;

            string value = Regex.Replace(line.Trim(), @"\|{2,}", "|");

            // Detectar delimitadores exteriores antes de dividir las celdas.
            bool hasLeadingPipe = value.StartsWith("|");
            bool hasTrailingPipe = value.EndsWith("|");

            if (hasLeadingPipe)
                value = value[1..];

            if (hasTrailingPipe && value.Length > 0)
                value = value[..^1];

            // Separar por pipes no escapados, conservando el contenido literal \\|.
            var cell = new StringBuilder();
            bool escaped = false;

            foreach (char character in value)
            {
                if (escaped)
                {
                    if (character == '|')
                        cell.Append('|');
                    else
                    {
                        cell.Append('\\');
                        cell.Append(character);
                    }

                    escaped = false;
                    continue;
                }

                if (character == '\\')
                {
                    escaped = true;
                    continue;
                }

                if (character == '|')
                {
                    cells.Add(cell.ToString().Trim());
                    cell.Clear();
                }
                else
                {
                    cell.Append(character);
                }
            }

            if (escaped)
                cell.Append('\\');

            cells.Add(cell.ToString().Trim());

            // Algunos modelos generan pipes exteriores duplicados (|| ... ||).
            // Esos delimitadores producen columnas vacías artificiales.
            if (hasLeadingPipe)
            {
                while (cells.Count > 0 && string.IsNullOrEmpty(cells[0]))
                    cells.RemoveAt(0);
            }

            if (hasTrailingPipe)
            {
                while (cells.Count > 0 && string.IsNullOrEmpty(cells[^1]))
                    cells.RemoveAt(cells.Count - 1);
            }

            return cells.Count >= 2;
        }

        private string DetectLanguage()
        {
            return DetectLanguage(Content);
        }

        private static string DetectLanguage(string content)
        {
            if (string.IsNullOrWhiteSpace(content))
                return "text";

            string code = content.Trim();

            // C#
            if (Regex.IsMatch(code,
                @"\b(using\s+[\w.]+;|namespace\s+[\w.]+|public\s+class|private\s+class|internal\s+class|async\s+Task|Task<|CancellationToken|Console\.WriteLine|Debug\.Log)\b",
                RegexOptions.IgnoreCase))
                return "csharp";

            // SQL
            if (Regex.IsMatch(code,
                @"\b(SELECT|INSERT\s+INTO|UPDATE\s+\w+\s+SET|DELETE\s+FROM|CREATE\s+TABLE|ALTER\s+TABLE|DROP\s+TABLE|JOIN|WHERE)\b",
                RegexOptions.IgnoreCase))
                return "sql";

            // Python
            if (Regex.IsMatch(code,
                @"\b(def\s+\w+\s*\(|import\s+\w+|from\s+\w+\s+import|print\s*\(|elif\b|self\.)",
                RegexOptions.IgnoreCase))
                return "python";

            // JavaScript / TypeScript
            if (Regex.IsMatch(code,
                @"\b(const|let|var)\s+\w+\s*=|console\.log\s*\(|function\s+\w+\s*\(|=>",
                RegexOptions.IgnoreCase))
                return "javascript";

            // JSON
            if (Regex.IsMatch(code,
                @"^\s*[\{\[][\s\S]*[\}\]]\s*$"))
                return "json";

            // XML / XAML / HTML
            if (Regex.IsMatch(code,
                @"<\?xml|<Window\b|<Grid\b|<StackPanel\b|<Page\b|<html\b|<body\b",
                RegexOptions.IgnoreCase))
                return "xml";

            // PowerShell
            if (Regex.IsMatch(code,
                @"(\$\w+\s*=|Get-\w+|Set-\w+|Start-\w+|Write-Host)",
                RegexOptions.IgnoreCase))
                return "powershell";

            // BAT / CMD
            if (Regex.IsMatch(code,
                @"(@echo\s+off|set\s+\w+=|echo\s+|start\s+)",
                RegexOptions.IgnoreCase))
                return "bat";

            return "text";
        }
    }
}
