using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using ChatSimproAI.Models.DataSources;

namespace ChatSimproAI.Infrastructure.DataSources;

public sealed class DatabaseValueCatalog
{
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromMinutes(3);
    private readonly DatabaseManager _databaseManager;
    private readonly ConcurrentDictionary<Guid, CacheEntry> _entries = new();
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _locks = new();

    public DatabaseValueCatalog(DatabaseManager databaseManager)
    {
        _databaseManager = databaseManager ?? throw new ArgumentNullException(nameof(databaseManager));
    }

    public async Task<IReadOnlyList<DatabaseValueMatch>> FindRelevantValuesAsync(
        DataSourceConfig config,
        DatabaseSchema schema,
        string question,
        CancellationToken cancellationToken = default)
    {
        string fingerprint = CreateFingerprint(config);
        if (!_entries.TryGetValue(config.Id, out CacheEntry? entry) ||
            entry.Fingerprint != fingerprint ||
            entry.ExpiresAt <= DateTimeOffset.UtcNow)
        {
            SemaphoreSlim gate = _locks.GetOrAdd(config.Id, _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync(cancellationToken);
            try
            {
                if (!_entries.TryGetValue(config.Id, out entry) ||
                    entry.Fingerprint != fingerprint ||
                    entry.ExpiresAt <= DateTimeOffset.UtcNow)
                {
                    var values = await _databaseManager.DiscoverTextValuesAsync(
                        config, schema, cancellationToken: cancellationToken);
                    entry = new CacheEntry(
                        fingerprint,
                        values,
                        DateTimeOffset.UtcNow.Add(CacheLifetime));
                    _entries[config.Id] = entry;
                }
            }
            finally
            {
                gate.Release();
            }
        }

        string[] questionTokens = Tokenize(question);
        if (questionTokens.Length == 0 || entry.Values.Count == 0)
            return Array.Empty<DatabaseValueMatch>();

        return entry.Values
            .Select(item => new
            {
                Item = item,
                Score = Score(questionTokens, Tokenize(item.Value))
            })
            .Where(item => item.Score >= 1)
            .OrderByDescending(item => item.Score)
            .ThenBy(item => item.Item.Value.Length)
            .Take(30)
            .Select(item => new DatabaseValueMatch(
                config.Id,
                config.Name,
                item.Item.Table,
                item.Item.Column,
                item.Item.Value,
                item.Score))
            .ToList();
    }

    public void Invalidate(Guid sourceId) => _entries.TryRemove(sourceId, out _);

    public void InvalidateAll() => _entries.Clear();

    private static int Score(IReadOnlyList<string> question, IReadOnlyList<string> value)
    {
        if (value.Count == 0)
            return 0;

        int score = 0;
        foreach (string requested in question)
        {
            if (value.Contains(requested, StringComparer.Ordinal))
            {
                score += 4;
                continue;
            }

            if (value.Any(candidate =>
                    candidate.StartsWith(requested, StringComparison.Ordinal) ||
                    requested.StartsWith(candidate, StringComparison.Ordinal)))
            {
                score += 2;
                continue;
            }

            if (value.Any(candidate => Similarity(requested, candidate) >= 0.82))
                score += 1;
        }

        return score;
    }

    private static string[] Tokenize(string text)
    {
        string normalized = Normalize(text);
        string[] ignored =
        {
            "que", "cual", "cuales", "cuanto", "cuantos", "cuanta", "cuantas",
            "dame", "muestra", "lista", "hay", "del", "de", "la", "el", "los",
            "las", "un", "una", "unos", "unas", "por", "para", "con", "sin",
            "en", "al", "es", "son", "fue", "fueron", "me", "se", "sus"
        };

        return Regex.Matches(normalized, @"[a-z0-9]+")
            .Select(match => match.Value)
            .Where(token => token.Length >= 3 && !ignored.Contains(token, StringComparer.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }

    private static string Normalize(string value)
    {
        string decomposed = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (char character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
                continue;

            builder.Append(char.IsLetterOrDigit(character) ? char.ToLowerInvariant(character) : ' ');
        }

        return Regex.Replace(builder.ToString(), @"\s+", " ").Trim();
    }

    private static double Similarity(string left, string right)
    {
        if (left == right)
            return 1d;
        if (left.Length == 0 || right.Length == 0)
            return 0d;

        int[] previous = Enumerable.Range(0, right.Length + 1).ToArray();
        int[] current = new int[right.Length + 1];

        for (int i = 1; i <= left.Length; i++)
        {
            current[0] = i;
            for (int j = 1; j <= right.Length; j++)
            {
                int cost = left[i - 1] == right[j - 1] ? 0 : 1;
                current[j] = Math.Min(
                    Math.Min(current[j - 1] + 1, previous[j] + 1),
                    previous[j - 1] + cost);
            }

            (previous, current) = (current, previous);
        }

        return 1d - (double)previous[right.Length] / Math.Max(left.Length, right.Length);
    }

    private static string CreateFingerprint(DataSourceConfig config)
    {
        string value = $"{config.Provider}\n{config.ConnectionString}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    }

    private sealed record CacheEntry(
        string Fingerprint,
        List<(string Table, string Column, string Value)> Values,
        DateTimeOffset ExpiresAt);
}

public sealed record DatabaseValueMatch(
    Guid SourceId,
    string SourceName,
    string Table,
    string Column,
    string Value,
    int MatchScore);
