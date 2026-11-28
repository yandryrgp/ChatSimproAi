using ChatSimproAI.Core.DataSources;
using ChatSimproAI.Models.DataSources;
using Microsoft.Data.Sqlite;
using System.Data.Common;

namespace ChatSimproAI.Infrastructure.DataSources.SQLite;

public sealed class SQLiteConnector : IDatabaseConnector
{
    public DatabaseProvider Provider => DatabaseProvider.SQLite;

    public DbConnection CreateConnection(string connectionString)
    {
        var builder = new SqliteConnectionStringBuilder(connectionString)
        {
            Mode = SqliteOpenMode.ReadOnly
        };

        return new SqliteConnection(builder.ToString());
    }

    public async Task<DatabaseSchema> DiscoverSchemaAsync(
        DbConnection connection,
        CancellationToken cancellationToken = default)
    {
        var schema = new DatabaseSchema
        {
            DatabaseName = connection.Database,
            Provider = "SQLite"
        };

        const string query = """
            SELECT name, type
            FROM sqlite_master
            WHERE type IN ('table', 'view')
              AND name NOT LIKE 'sqlite_%'
            ORDER BY type, name;
            """;

        await using var command = connection.CreateCommand();
        command.CommandText = query;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var objects = new List<(string Name, string Type)>();

        while (await reader.ReadAsync(cancellationToken))
        {
            objects.Add((reader.GetString(0), reader.GetString(1)));
        }

        await reader.CloseAsync();

        foreach (var item in objects)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var table = new TableSchema
            {
                Name = item.Name,
                Type = item.Type
            };

            string safeName = item.Name.Replace("\"", "\"\"");

            await using var columnCommand = connection.CreateCommand();
            columnCommand.CommandText = $"PRAGMA table_info(\"{safeName}\");";

            await using var columnReader = await columnCommand.ExecuteReaderAsync(cancellationToken);

            while (await columnReader.ReadAsync(cancellationToken))
            {
                table.Columns.Add(new ColumnSchema
                {
                    Name = columnReader.GetString(1),
                    DataType = columnReader.IsDBNull(2) ? string.Empty : columnReader.GetString(2),
                    IsNullable = columnReader.GetInt32(3) == 0 && columnReader.GetInt32(5) == 0,
                    IsPrimaryKey = columnReader.GetInt32(5) > 0
                });
            }

            schema.Tables.Add(table);
        }

        return schema;
    }
}
