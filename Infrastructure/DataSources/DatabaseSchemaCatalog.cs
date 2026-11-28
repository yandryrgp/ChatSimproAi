using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using ChatSimproAI.Models.DataSources;

namespace ChatSimproAI.Infrastructure.DataSources;

/// <summary>
/// Mantiene en memoria los esquemas descubiertos para evitar inspeccionar la base
/// de datos en cada pregunta. Los cambios de conexión invalidan automáticamente la entrada.
/// </summary>
public sealed class DatabaseSchemaCatalog
{
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromMinutes(5);

    private readonly DatabaseManager _databaseManager;
    private readonly ConcurrentDictionary<Guid, CacheEntry> _entries = new();
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _locks = new();

    public DatabaseSchemaCatalog(DatabaseManager databaseManager)
    {
        _databaseManager = databaseManager ?? throw new ArgumentNullException(nameof(databaseManager));
    }

    public Task<DatabaseSchema> GetSchemaAsync(
        DataSourceConfig config,
        CancellationToken cancellationToken = default)
    {
        return GetSchemaAsync(config, forceRefresh: false, cancellationToken);
    }

    public Task<DatabaseSchema> RefreshAsync(
        DataSourceConfig config,
        CancellationToken cancellationToken = default)
    {
        return GetSchemaAsync(config, forceRefresh: true, cancellationToken);
    }

    public void Invalidate(Guid sourceId)
    {
        _entries.TryRemove(sourceId, out _);
    }

    public void InvalidateAll()
    {
        _entries.Clear();
    }

    private async Task<DatabaseSchema> GetSchemaAsync(
        DataSourceConfig config,
        bool forceRefresh,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(config);

        string fingerprint = CreateFingerprint(config);
        if (!forceRefresh &&
            _entries.TryGetValue(config.Id, out var cached) &&
            cached.Fingerprint == fingerprint &&
            cached.ExpiresAt > DateTimeOffset.UtcNow)
        {
            return cached.Schema;
        }

        SemaphoreSlim gate = _locks.GetOrAdd(config.Id, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);

        try
        {
            if (!forceRefresh &&
                _entries.TryGetValue(config.Id, out cached) &&
                cached.Fingerprint == fingerprint &&
                cached.ExpiresAt > DateTimeOffset.UtcNow)
            {
                return cached.Schema;
            }

            DatabaseSchema schema = await _databaseManager.ConnectAndDiscoverAsync(
                config,
                cancellationToken);

            _entries[config.Id] = new CacheEntry(
                fingerprint,
                schema,
                DateTimeOffset.UtcNow.Add(CacheLifetime));

            return schema;
        }
        finally
        {
            gate.Release();
        }
    }

    private static string CreateFingerprint(DataSourceConfig config)
    {
        string value = $"{config.Provider}\n{config.ConnectionString}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    }

    private sealed record CacheEntry(
        string Fingerprint,
        DatabaseSchema Schema,
        DateTimeOffset ExpiresAt);
}
