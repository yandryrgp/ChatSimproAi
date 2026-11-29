using ChatSimproAI.Core.DataSources;
using ChatSimproAI.Models.DataSources;
using MySqlConnector;
using System.Data.Common;

namespace ChatSimproAI.Infrastructure.DataSources.MySQL;

public sealed class MySqlDatabaseConnector : IDatabaseConnector
{
    public DatabaseProvider Provider => DatabaseProvider.MySQL;

    public DbConnection CreateConnection(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new ArgumentException("La cadena de conexión MySQL está vacía.", nameof(connectionString));

        var builder = new MySqlConnectionStringBuilder(connectionString)
        {
            AllowLoadLocalInfile = false,
            ConnectionTimeout = 10,
            DefaultCommandTimeout = 15
        };

        return new MySqlConnection(builder.ConnectionString);
    }

    public async Task<DatabaseSchema> DiscoverSchemaAsync(
        DbConnection connection,
        CancellationToken cancellationToken = default)
    {
        var schema = new DatabaseSchema
        {
            DatabaseName = connection.Database,
            Provider = "MySQL"
        };

        const string tablesQuery = """
            SELECT TABLE_NAME, TABLE_TYPE
            FROM information_schema.TABLES
            WHERE TABLE_SCHEMA = DATABASE()
            ORDER BY TABLE_TYPE, TABLE_NAME;
            """;

        var tables = new List<TableSchema>();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = tablesQuery;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);

            while (await reader.ReadAsync(cancellationToken))
            {
                tables.Add(new TableSchema
                {
                    Name = reader.GetString(0),
                    Type = string.Equals(reader.GetString(1), "VIEW", StringComparison.OrdinalIgnoreCase)
                        ? "VIEW"
                        : "TABLE"
                });
            }
        }

        foreach (TableSchema table in tables)
        {
            cancellationToken.ThrowIfCancellationRequested();

            const string columnsQuery = """
                SELECT COLUMN_NAME, COLUMN_TYPE, IS_NULLABLE, COLUMN_KEY
                FROM information_schema.COLUMNS
                WHERE TABLE_SCHEMA = DATABASE()
                  AND TABLE_NAME = @tableName
                ORDER BY ORDINAL_POSITION;
                """;

            await using (var command = connection.CreateCommand())
            {
                command.CommandText = columnsQuery;
                AddParameter(command, "@tableName", table.Name);

                await using var reader = await command.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    table.Columns.Add(new ColumnSchema
                    {
                        Name = reader.GetString(0),
                        DataType = reader.GetString(1),
                        IsNullable = string.Equals(reader.GetString(2), "YES", StringComparison.OrdinalIgnoreCase),
                        IsPrimaryKey = string.Equals(reader.GetString(3), "PRI", StringComparison.OrdinalIgnoreCase)
                    });
                }
            }

            const string foreignKeysQuery = """
                SELECT CONSTRAINT_NAME, COLUMN_NAME, REFERENCED_TABLE_NAME, REFERENCED_COLUMN_NAME,
                       ORDINAL_POSITION
                FROM information_schema.KEY_COLUMN_USAGE
                WHERE TABLE_SCHEMA = DATABASE()
                  AND TABLE_NAME = @tableName
                  AND REFERENCED_TABLE_NAME IS NOT NULL
                ORDER BY CONSTRAINT_NAME, ORDINAL_POSITION;
                """;

            var constraintIds = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            await using (var command = connection.CreateCommand())
            {
                command.CommandText = foreignKeysQuery;
                AddParameter(command, "@tableName", table.Name);

                await using var reader = await command.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    string constraintName = reader.GetString(0);
                    if (!constraintIds.TryGetValue(constraintName, out int constraintId))
                    {
                        constraintId = constraintIds.Count + 1;
                        constraintIds.Add(constraintName, constraintId);
                    }

                    table.ForeignKeys.Add(new ForeignKeySchema
                    {
                        ConstraintId = constraintId,
                        Sequence = Convert.ToInt32(reader.GetValue(4), System.Globalization.CultureInfo.InvariantCulture) - 1,
                        Column = reader.GetString(1),
                        ReferencedTable = reader.GetString(2),
                        ReferencedColumn = reader.GetString(3)
                    });
                }
            }

            schema.Tables.Add(table);
        }

        return schema;
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        DbParameter parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
