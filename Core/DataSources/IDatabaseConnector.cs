using ChatSimproAI.Models.DataSources;
using System.Data.Common;

namespace ChatSimproAI.Core.DataSources;

public interface IDatabaseConnector
{
    DatabaseProvider Provider { get; }

    DbConnection CreateConnection(string connectionString);

    Task<DatabaseSchema> DiscoverSchemaAsync(
        DbConnection connection,
        CancellationToken cancellationToken = default);
}
