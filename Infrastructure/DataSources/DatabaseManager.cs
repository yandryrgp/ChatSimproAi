using ChatSimproAI.Core.DataSources;
using ChatSimproAI.Models.DataSources;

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
        ArgumentNullException.ThrowIfNull(config);

        if (!config.IsEnabled)
            throw new InvalidOperationException("La fuente de datos está deshabilitada.");

        if (!config.ReadOnly)
            throw new InvalidOperationException("Las conexiones de escritura no están habilitadas. Las fuentes deben configurarse como solo lectura.");

        if (string.IsNullOrWhiteSpace(config.ConnectionString))
            throw new InvalidOperationException("La cadena de conexión está vacía.");

        var connector = _factory.GetConnector(config.Provider);

        await using var connection = connector.CreateConnection(config.ConnectionString);
        await connection.OpenAsync(cancellationToken);

        return await connector.DiscoverSchemaAsync(connection, cancellationToken);
    }
}
