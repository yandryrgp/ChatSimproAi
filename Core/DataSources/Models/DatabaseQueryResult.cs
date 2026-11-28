namespace ChatSimproAI.Models.DataSources;

public sealed class DatabaseQueryResult
{
    public List<string> Columns { get; init; } = new();
    public List<List<string?>> Rows { get; init; } = new();
    public int ReturnedRows => Rows.Count;
    public bool Truncated { get; init; }
}
