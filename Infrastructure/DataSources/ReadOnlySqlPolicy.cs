using System.Text.RegularExpressions;

namespace ChatSimproAI.Infrastructure.DataSources;

public static class ReadOnlySqlPolicy
{
    private static readonly Regex ForbiddenTokens = new(
        @"\b(INSERT|UPDATE|DELETE|UPSERT|REPLACE|CREATE|ALTER|DROP|TRUNCATE|GRANT|REVOKE|EXEC|EXECUTE|CALL|PRAGMA|ATTACH|DETACH|VACUUM|REINDEX|ANALYZE|BEGIN|COMMIT|ROLLBACK|SAVEPOINT|RELEASE|LOAD_EXTENSION)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex SelectStatement = new(
        @"^SELECT\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static string Validate(string sql)
    {
        if (string.IsNullOrWhiteSpace(sql))
            throw new InvalidOperationException("La IA no generó una consulta SQL.");

        string query = sql.Trim();

        if (query.Contains("--", StringComparison.Ordinal) ||
            query.Contains("/*", StringComparison.Ordinal) ||
            query.Contains("*/", StringComparison.Ordinal))
            throw new InvalidOperationException("La consulta contiene comentarios SQL y fue rechazada.");

        int semicolon = query.IndexOf(';');
        if (semicolon >= 0)
        {
            if (semicolon != query.Length - 1 || query.LastIndexOf(';') != semicolon)
                throw new InvalidOperationException("Solo se permite una sentencia SQL por consulta.");

            query = query[..semicolon].TrimEnd();
        }

        if (!SelectStatement.IsMatch(query))
            throw new InvalidOperationException("Solo se permiten consultas SELECT.");

        if (ForbiddenTokens.IsMatch(query))
            throw new InvalidOperationException("La consulta contiene una operación SQL no permitida.");

        if (query.Contains('\0'))
            throw new InvalidOperationException("La consulta contiene caracteres no válidos.");

        return query;
    }
}
