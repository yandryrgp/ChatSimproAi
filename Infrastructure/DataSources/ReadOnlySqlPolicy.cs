using System.Text;
using System.Text.RegularExpressions;
using ChatSimproAI.Models.DataSources;

namespace ChatSimproAI.Infrastructure.DataSources;

public static class ReadOnlySqlPolicy
{
    private static readonly Regex ForbiddenTokens = new(
        @"\b(INSERT|UPDATE|DELETE|UPSERT|CREATE|ALTER|DROP|TRUNCATE|GRANT|REVOKE|EXEC|EXECUTE|CALL|PRAGMA|ATTACH|DETACH|VACUUM|REINDEX|ANALYZE|BEGIN|COMMIT|ROLLBACK|SAVEPOINT|RELEASE|LOAD_EXTENSION)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex SelectStatement = new(
        @"^(SELECT|WITH)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex MySqlUnsafeSelectFeatures = new(
        @"\bINTO\s+(OUTFILE|DUMPFILE|@)|\bFOR\s+UPDATE\b|\bLOCK\s+IN\s+SHARE\s+MODE\b|\bFOR\s+SHARE\b|\b(LOAD_FILE|GET_LOCK|RELEASE_LOCK|SLEEP|BENCHMARK)\s*\(",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex MySqlExecutableComment = new(
        @"/\*!",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static string Validate(string sql, DatabaseProvider provider = DatabaseProvider.SQLite)
    {
        if (string.IsNullOrWhiteSpace(sql))
            throw new InvalidOperationException("La IA no generó una consulta SQL.");

        string query = sql.Trim();

        // MySQL ejecuta comentarios de versión /*! ... */ como SQL.
        // No se pueden tratar como comentarios ordinarios durante la validación.
        if (provider == DatabaseProvider.MySQL && MySqlExecutableComment.IsMatch(query))
            throw new InvalidOperationException("No se permiten comentarios ejecutables de MySQL.");

        string queryForValidation = RemoveComments(query);

        int semicolon = queryForValidation.IndexOf(';');
        if (semicolon >= 0)
        {
            if (semicolon != queryForValidation.Length - 1 ||
                queryForValidation.LastIndexOf(';') != semicolon)
                throw new InvalidOperationException("Solo se permite una sentencia SQL por consulta.");

            query = query[..semicolon].TrimEnd();
            queryForValidation = queryForValidation[..semicolon].TrimEnd();
        }

        if (!SelectStatement.IsMatch(queryForValidation) ||
            (queryForValidation.StartsWith("WITH", StringComparison.OrdinalIgnoreCase) &&
             !Regex.IsMatch(queryForValidation, @"\bSELECT\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)))
            throw new InvalidOperationException("Solo se permiten consultas de lectura SELECT o CTE que terminen en SELECT.");

        if (ForbiddenTokens.IsMatch(queryForValidation))
            throw new InvalidOperationException("La consulta contiene una operación SQL no permitida.");

        if (provider == DatabaseProvider.MySQL &&
            MySqlUnsafeSelectFeatures.IsMatch(queryForValidation))
        {
            throw new InvalidOperationException(
                "La consulta contiene una operación MySQL no permitida para el acceso de solo lectura.");
        }

        if (query.Contains('\0'))
            throw new InvalidOperationException("La consulta contiene caracteres no válidos.");

        return query;
    }

    private static string RemoveComments(string sql)
    {
        var result = new StringBuilder(sql.Length);
        char quote = '\0';
        bool bracketIdentifier = false;

        for (int i = 0; i < sql.Length; i++)
        {
            char current = sql[i];
            char next = i + 1 < sql.Length ? sql[i + 1] : '\0';

            if (quote != '\0')
            {
                result.Append(current);
                if (current == quote)
                {
                    if (next == quote)
                    {
                        result.Append(next);
                        i++;
                    }
                    else
                    {
                        quote = '\0';
                    }
                }
                continue;
            }

            if (bracketIdentifier)
            {
                result.Append(current);
                if (current == ']')
                    bracketIdentifier = false;
                continue;
            }

            if (current is '\'' or '"' or '`')
            {
                quote = current;
                result.Append(current);
                continue;
            }

            if (current == '[')
            {
                bracketIdentifier = true;
                result.Append(current);
                continue;
            }

            if (current == '-' && next == '-')
            {
                result.Append("  ");
                i += 2;
                while (i < sql.Length && sql[i] is not '\r' and not '\n')
                {
                    result.Append(' ');
                    i++;
                }
                if (i < sql.Length)
                    result.Append(sql[i]);
                continue;
            }

            if (current == '/' && next == '*')
            {
                result.Append("  ");
                i += 2;
                while (i < sql.Length)
                {
                    if (sql[i] == '*' && i + 1 < sql.Length && sql[i + 1] == '/')
                    {
                        result.Append("  ");
                        i++;
                        break;
                    }

                    result.Append(sql[i] is '\r' or '\n' ? sql[i] : ' ');
                    i++;
                }
                continue;
            }

            result.Append(current);
        }

        return result.ToString();
    }
}
