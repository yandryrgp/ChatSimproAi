using ChatSimproAI.Core.DataSources;
using ChatSimproAI.Models.DataSources;
using System.Data.Common;
using System.Globalization;

namespace ChatSimproAI.Infrastructure.DataSources;

public sealed class DatabaseManager
{
    private readonly DatabaseConnectorFactory _factory;

    public DatabaseManager(DatabaseConnectorFactory factory)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
    }

    public async Task<DatabaseSchema> ConnectAndDiscoverAsync(
        DataSourceConfig config,
        CancellationToken cancellationToken = default)
    {
        ValidateConfig(config);

        var connector = _factory.GetConnector(config.Provider);
        await using var connection = connector.CreateConnection(config.ConnectionString);
        await connection.OpenAsync(cancellationToken);

        return await connector.DiscoverSchemaAsync(connection, cancellationToken);
    }

    public async Task<List<(string Table, string Column, string Value)>> DiscoverTextValuesAsync(
        DataSourceConfig config,
        DatabaseSchema schema,
        int maxColumns = 80,
        int maxValuesPerColumn = 50,
        CancellationToken cancellationToken = default)
    {
        ValidateConfig(config);

        if (maxColumns is < 1 or > 100)
            throw new ArgumentOutOfRangeException(nameof(maxColumns));
        if (maxValuesPerColumn is < 1 or > 200)
            throw new ArgumentOutOfRangeException(nameof(maxValuesPerColumn));

        var connector = _factory.GetConnector(config.Provider);
        await using var connection = connector.CreateConnection(config.ConnectionString);
        await connection.OpenAsync(cancellationToken);

        var candidates = schema.Tables
            .SelectMany(table => table.Columns
                .Where(column => !IsClearlyNonText(column.DataType))
                .Select(column => (Table: table.Name, Column: column.Name, DataType: column.DataType)))
            .Take(maxColumns)
            .ToList();

        var values = new List<(string Table, string Column, string Value)>();

        foreach (var candidate in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();

            string tableName = QuoteIdentifier(candidate.Table, config.Provider);
            string columnName = QuoteIdentifier(candidate.Column, config.Provider);

            await using var command = connection.CreateCommand();
            command.CommandText = config.Provider == DatabaseProvider.MySQL
                ? $"""
                    SELECT DISTINCT value
                    FROM (
                        SELECT CAST({columnName} AS CHAR) AS value
                        FROM {tableName}
                        WHERE {columnName} IS NOT NULL
                          AND TRIM(CAST({columnName} AS CHAR)) <> ''
                        LIMIT 1500
                    ) AS source_values
                    LIMIT {maxValuesPerColumn};
                    """
                : $"""
                    SELECT DISTINCT value
                    FROM (
                        SELECT CAST({columnName} AS TEXT) AS value
                        FROM {tableName}
                        WHERE typeof({columnName}) = 'text'
                          AND TRIM(CAST({columnName} AS TEXT)) <> ''
                        LIMIT 1500
                    )
                    LIMIT {maxValuesPerColumn};
                    """;
            command.CommandTimeout = 8;

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                if (reader.IsDBNull(0))
                    continue;

                string value = reader.GetString(0).Trim();
                if (value.Length is > 0 and <= 160)
                    values.Add((candidate.Table, candidate.Column, value));
            }
        }

        return values;
    }

    private static bool IsClearlyNonText(string dataType)
    {
        string type = dataType.Trim().ToUpperInvariant();
        return type.Contains("INT", StringComparison.Ordinal) ||
               type.Contains("REAL", StringComparison.Ordinal) ||
               type.Contains("FLOA", StringComparison.Ordinal) ||
               type.Contains("DOUB", StringComparison.Ordinal) ||
               type.Contains("NUM", StringComparison.Ordinal) ||
               type.Contains("DEC", StringComparison.Ordinal) ||
               type.Contains("BOOL", StringComparison.Ordinal) ||
               type.Contains("BLOB", StringComparison.Ordinal) ||
               type.Contains("BINARY", StringComparison.Ordinal);
    }

    private static string QuoteIdentifier(string identifier, DatabaseProvider provider)
    {
        return provider == DatabaseProvider.MySQL
            ? "`" + identifier.Replace("`", "``", StringComparison.Ordinal) + "`"
            : "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }

    public async Task<DatabaseQueryResult> ExecuteReadOnlyQueryAsync(
        DataSourceConfig config,
        string sql,
        int maxRows = 100,
        CancellationToken cancellationToken = default)
    {
        ValidateConfig(config);

        if (maxRows is < 1 or > 500)
            throw new ArgumentOutOfRangeException(nameof(maxRows), "El límite debe estar entre 1 y 500.");

        string safeSql = ReadOnlySqlPolicy.Validate(sql, config.Provider);
        var connector = _factory.GetConnector(config.Provider);

        await using var connection = connector.CreateConnection(config.ConnectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = safeSql;
        command.CommandTimeout = 15;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var columns = Enumerable.Range(0, reader.FieldCount)
            .Select(reader.GetName)
            .ToList();

        var rows = new List<List<string?>>();
        bool truncated = false;

        while (await reader.ReadAsync(cancellationToken))
        {
            if (rows.Count >= maxRows)
            {
                truncated = true;
                break;
            }

            var row = new List<string?>(reader.FieldCount);
            for (int i = 0; i < reader.FieldCount; i++)
            {
                if (await reader.IsDBNullAsync(i, cancellationToken))
                {
                    row.Add(null);
                    continue;
                }

                object value = reader.GetValue(i);
                string text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
                row.Add(text.Length > 2000 ? text[..2000] + "…" : text);
            }

            rows.Add(row);
        }

        return new DatabaseQueryResult
        {
            Columns = columns,
            Rows = rows,
            Truncated = truncated
        };
    }

    private static void ValidateConfig(DataSourceConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        if (!config.IsEnabled)
            throw new InvalidOperationException("La fuente de datos está deshabilitada.");

        if (!config.ReadOnly)
            throw new InvalidOperationException(
                "Las conexiones de escritura no están habilitadas. Las fuentes deben configurarse como solo lectura.");

        if (string.IsNullOrWhiteSpace(config.ConnectionString))
            throw new InvalidOperationException("La cadena de conexión está vacía.");
    }
}
