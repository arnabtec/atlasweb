namespace AtlasWeb.Contracts;

public sealed record SearchResponse(IReadOnlyList<SearchMatch> Results);
