using AtlasWeb.Contracts;

namespace AtlasWeb.Services;

public interface IDocumentSearchService
{
    Task<SearchResponse> SearchAsync(string query, int topK, CancellationToken cancellationToken);
}
