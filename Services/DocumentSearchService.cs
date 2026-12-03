using System.Net;
using AtlasWeb.Contracts;
using AtlasWeb.Exceptions;

namespace AtlasWeb.Services;

public sealed class DocumentSearchService(
    InMemoryDocumentStore store,
    IEmbeddingService embeddingService) : IDocumentSearchService
{
    public async Task<SearchResponse> SearchAsync(
        string query,
        int topK,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            throw new ArgumentException("A non-empty search query is required.", nameof(query));
        }

        if (topK is < 1 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(topK), "The result count must be between 1 and 100.");
        }

        var chunks = store.GetChunks();
        if (chunks.Count == 0)
        {
            return new SearchResponse([]);
        }

        var embeddings = await embeddingService.EmbedAsync([query], cancellationToken);
        if (embeddings.Count != 1)
        {
            throw new EmbeddingProviderException(
                "The embedding provider returned an incomplete embeddings response.",
                HttpStatusCode.BadGateway);
        }

        var queryEmbedding = embeddings[0];
        if (queryEmbedding.Length == 0 ||
            queryEmbedding.Any(value => !float.IsFinite(value)) ||
            queryEmbedding.All(value => value == 0))
        {
            throw new EmbeddingProviderException(
                "The embedding provider returned an invalid embedding vector.",
                HttpStatusCode.BadGateway);
        }

        var matches = chunks
            .Select(chunk => new SearchMatch(
                chunk.DocumentId,
                chunk.FileName,
                chunk.ChunkIndex,
                chunk.Text,
                CosineSimilarity(queryEmbedding, chunk.Embedding)))
            .OrderByDescending(match => match.Score)
            .ThenBy(match => match.DocumentId)
            .ThenBy(match => match.ChunkIndex)
            .Take(topK)
            .ToArray();

        return new SearchResponse(matches);
    }

    private static double CosineSimilarity(IReadOnlyList<float> left, IReadOnlyList<float> right)
    {
        if (left.Count != right.Count)
        {
            throw new EmbeddingProviderException(
                "The embedding provider returned a vector dimension that does not match the existing index.",
                HttpStatusCode.BadGateway);
        }

        double dotProduct = 0;
        double leftMagnitudeSquared = 0;
        double rightMagnitudeSquared = 0;

        for (var index = 0; index < left.Count; index++)
        {
            dotProduct += left[index] * right[index];
            leftMagnitudeSquared += left[index] * left[index];
            rightMagnitudeSquared += right[index] * right[index];
        }

        if (leftMagnitudeSquared == 0 || rightMagnitudeSquared == 0)
        {
            throw new EmbeddingProviderException(
                "The embedding provider returned a zero-length vector.",
                HttpStatusCode.BadGateway);
        }

        return dotProduct / (Math.Sqrt(leftMagnitudeSquared) * Math.Sqrt(rightMagnitudeSquared));
    }
}
