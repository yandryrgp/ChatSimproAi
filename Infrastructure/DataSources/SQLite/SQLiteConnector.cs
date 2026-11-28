
using ChatSimproAI.Models.DataSources;
using Microsoft.Data.Sqlite;
using System.Data.Common;

namespace ChatSimproAI.Services.DataSources
{
    public interface IDatabaseConnector
    {
        DatabaseProvider Provider { get; }

        DbConnection CreateConnection(string connectionString);

        Task<DatabaseSchema> DiscoverSchemaAsync(
            DbConnection connection,
            CancellationToken cancellationToken = default);
    }

    public class SQLiteConnector : IDatabaseConnector
    {
        public DatabaseProvider Provider => DatabaseProvider.SQLite;

        public DbConnection CreateConnection(string connectionString)
        {
            return new SqliteConnection(connectionString);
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

            await using var reader =
                await command.ExecuteReaderAsync(cancellationToken);

            var objects = new List<(string Name, string Type)>();

            while (await reader.ReadAsync(cancellationToken))
            {
                objects.Add((
                    reader.GetString(0),
                    reader.GetString(1)
                ));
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

                columnCommand.CommandText =
                    $"PRAGMA table_info(\"{safeName}\");";

                await using var columnReader =
                    await columnCommand.ExecuteReaderAsync(cancellationToken);

                while (await columnReader.ReadAsync(cancellationToken))
                {
                    table.Columns.Add(new ColumnSchema
                    {
                        Name = columnReader.GetString(1),
                        DataType = columnReader.IsDBNull(2)
                            ? string.Empty
                            : columnReader.GetString(2),

                        IsNullable = columnReader.GetInt32(3) == 0 &&
                                     columnReader.GetInt32(5) == 0,

                        IsPrimaryKey = columnReader.GetInt32(5) > 0
                    });
                }

                schema.Tables.Add(table);
            }

            return schema;
        }
    }

    public class DatabaseConnectorFactory
    {
        private readonly Dictionary<DatabaseProvider, IDatabaseConnector>
            _connectors;

        public DatabaseConnectorFactory()
        {
            _connectors = new Dictionary<DatabaseProvider, IDatabaseConnector>
            {
                { DatabaseProvider.SQLite, new SQLiteConnector() }
            };
        }

        public IDatabaseConnector GetConnector(DatabaseProvider provider)
        {
            if (_connectors.TryGetValue(provider, out var connector))
                return connector;

            throw new NotSupportedException(
                $"El proveedor {provider} todavía no está implementado.");
        }

        public void RegisterConnector(IDatabaseConnector connector)
        {
            _connectors[connector.Provider] = connector;
        }
    }

    public class DatabaseManager
    {
        private readonly DatabaseConnectorFactory _factory;

        public DatabaseManager(DatabaseConnectorFactory factory)
        {
            _factory = factory;
        }

        public async Task<DatabaseSchema> ConnectAndDiscoverAsync(
            DataSourceConfig config,
            CancellationToken cancellationToken = default)
        {
            if (config == null)
                throw new ArgumentNullException(nameof(config));

            if (!config.IsEnabled)
                throw new InvalidOperationException(
                    "La fuente de datos está deshabilitada.");

            if (string.IsNullOrWhiteSpace(config.ConnectionString))
                throw new InvalidOperationException(
                    "La cadena de conexión está vacía.");

            var connector = _factory.GetConnector(config.Provider);

            await using var connection =
                connector.CreateConnection(config.ConnectionString);

            await connection.OpenAsync(cancellationToken);

            return await connector.DiscoverSchemaAsync(
                connection,
                cancellationToken);
        }
    }


}
