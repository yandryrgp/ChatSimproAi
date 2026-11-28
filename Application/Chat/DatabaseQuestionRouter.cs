using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ChatSimproAI.Application.Chat;

/// <summary>
/// Clasifica las preguntas antes de abrir conexiones o exponer el esquema al planificador.
/// El acceso a datos requiere una referencia explícita a información almacenada o a la BD.
/// </summary>
public static class DatabaseQuestionRouter
{
    private static readonly string[] DocumentTerms =
    [
        "documento", "documentos", "archivo", "archivos", "carpeta",
        "carpetas", "pdf", "docx", "txt", "informe", "manual",
        "adjunto", "adjuntos", "fichero", "ficheros"
    ];

    private static readonly string[] DatabaseTerms =
    [
        "base de datos", "bases de datos", "bd", "database",
        "sql", "tabla", "tablas", "registro", "registros",
        "dato almacenado", "datos almacenados", "dato registrado",
        "datos registrados"
    ];

    private static readonly string[] SchemaTerms =
    [
        "estructura", "esquema", "que tablas", "qué tablas",
        "lista de tablas", "listar tablas", "columnas",
        "campos de la tabla", "describe la tabla"
    ];

    public static bool TryExtractDatabaseCommand(string? message, out string question)
    {
        question = message?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(question))
            return false;

        var match = Regex.Match(question, @"^/db(?:\\s+|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (!match.Success)
            return false;

        question = question[match.Length..].Trim();
        return true;
    }

    public static bool IsDatabaseQuestion(string? question)
    {
        if (string.IsNullOrWhiteSpace(question))
            return false;

        string normalized = Normalize(question);
        bool explicitlyMentionsDatabase =
            normalized.Contains("base de datos", StringComparison.Ordinal) ||
            normalized.Contains("bases de datos", StringComparison.Ordinal) ||
            Regex.IsMatch(normalized, @"\bbd\b|\bdatabase\b|\bsql\b");

        bool asksAboutDocuments = DocumentTerms.Any(term =>
            normalized.Contains(term, StringComparison.Ordinal));

        // Una solicitud documental no debe activar SQL por coincidencias accidentales.
        if (asksAboutDocuments && !explicitlyMentionsDatabase)
            return false;

        return explicitlyMentionsDatabase ||
               DatabaseTerms.Any(term => normalized.Contains(term, StringComparison.Ordinal));
    }

    public static bool IsSchemaQuestion(string? question)
    {
        if (string.IsNullOrWhiteSpace(question))
            return false;

        string normalized = Normalize(question);
        return SchemaTerms.Any(term =>
            normalized.Contains(Normalize(term), StringComparison.Ordinal));
    }

    private static string Normalize(string value)
    {
        string decomposed = value.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        string withoutDiacritics = string.Concat(decomposed.Where(character =>
            CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark));

        return Regex.Replace(withoutDiacritics, @"\s+", " ").Trim();
    }
}
