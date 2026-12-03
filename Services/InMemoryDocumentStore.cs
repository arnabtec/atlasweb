using System.Net;
using AtlasWeb.Exceptions;
using AtlasWeb.Models;

namespace AtlasWeb.Services;

public sealed class InMemoryDocumentStore
{
    private readonly object _gate = new();
    private readonly Dictionary<Guid, IReadOnlyList<IndexedChunk>> _documents = [];

    public void AddDocument(
        Guid documentId,
        string fileName,
        IReadOnlyList<string> chunks,
        IReadOnlyList<float[]> embeddings)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentNullException.ThrowIfNull(chunks);
        ArgumentNullException.ThrowIfNull(embeddings);

        if (chunks.Count == 0 || chunks.Count != embeddings.Count)
        {
            throw new ArgumentException("Each indexed chunk must have exactly one embedding.");
        }

        var vectorDimension = embeddings[0].Length;
        if (vectorDimension == 0 ||
            embeddings.Any(vector =>
                vector.Length != vectorDimension ||
                vector.Any(value => !float.IsFinite(value)) ||
                vector.All(value => value == 0)))
        {
            throw new EmbeddingProviderException(
                "The embedding provider returned vectors with inconsistent dimensions.",
                HttpStatusCode.BadGateway);
        }

        var indexedChunks = chunks.Select((text, index) =>
            new IndexedChunk(documentId, fileName, index, text, embeddings[index].ToArray())).ToArray();

        lock (_gate)
        {
            var existingDimension = _documents.Values
                .SelectMany(document => document)
                .Select(chunk => chunk.Embedding.Length)
                .FirstOrDefault();

            if (existingDimension != 0 && existingDimension != vectorDimension)
            {
                throw new EmbeddingProviderException(
                    "The embedding provider returned a vector dimension that does not match the existing index.",
                    HttpStatusCode.BadGateway);
            }

            _documents.Add(documentId, indexedChunks);
        }
    }

    public IReadOnlyList<IndexedChunk> GetChunks()
    {
        lock (_gate)
        {
            return _documents.Values.SelectMany(document => document).ToArray();
        }
    }
}
