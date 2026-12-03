namespace AtlasWeb.Contracts;

public sealed class SearchRequest
{
    public string Query { get; init; } = string.Empty;

    public int? TopK { get; init; }
}
