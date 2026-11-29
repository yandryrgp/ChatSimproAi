using ChatSimproAI.Core.DataSources;
using ChatSimproAI.Models.DataSources;
using ChatSimproAI.Infrastructure.DataSources.SQLite;
using ChatSimproAI.Infrastructure.DataSources.MySQL;

namespace ChatSimproAI.Infrastructure.DataSources;

public sealed class DatabaseConnectorFactory
{
    private readonly Dictionary<DatabaseProvider, IDatabaseConnector> _connectors = new();

    public DatabaseConnectorFactory()
    {
        RegisterConnector(new SQLiteConnector());
        RegisterConnector(new MySqlDatabaseConnector());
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
        ArgumentNullException.ThrowIfNull(connector);
        _connectors[connector.Provider] = connector;
    }
}
