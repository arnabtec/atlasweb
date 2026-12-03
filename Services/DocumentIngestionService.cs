using AtlasWeb.Contracts;
using AtlasWeb.Exceptions;

namespace AtlasWeb.Services;

public sealed class DocumentIngestionService(
    IDocumentTextExtractor textExtractor,
    ITextChunker chunker,
    IEmbeddingService embeddingService,
    InMemoryDocumentStore store) : IDocumentIngestionService
{
    public const long MaxFileSizeBytes = 10 * 1024 * 1024;
    private const int EmbeddingBatchSize = 64;

    public async Task<UploadDocumentResponse> IngestAsync(
        string fileName,
        long fileLength,
        Stream stream,
        CancellationToken cancellationToken)
    {
        if (fileLength <= 0)
        {
            throw new DocumentValidationException("The uploaded file is empty.");
        }

        if (fileLength > MaxFileSizeBytes)
        {
            throw new DocumentValidationException("The uploaded file exceeds the 10 MiB size limit.");
        }

        if (string.IsNullOrWhiteSpace(fileName))
        {
            throw new DocumentValidationException("A valid file name is required.");
        }

        var safeFileName = Path.GetFileName(fileName.Replace('\\', '/'));
        if (string.IsNullOrWhiteSpace(safeFileName))
        {
            throw new DocumentValidationException("A valid file name is required.");
        }

        var text = textExtractor.ExtractText(stream, safeFileName);
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new DocumentValidationException("The uploaded document contains no extractable text.");
        }

        var chunks = chunker.Split(text);
        if (chunks.Count == 0)
        {
            throw new DocumentValidationException("The uploaded document contains no extractable text.");
        }

        var embeddings = new List<float[]>(chunks.Count);
        for (var offset = 0; offset < chunks.Count; offset += EmbeddingBatchSize)
        {
            var batch = chunks.Skip(offset).Take(EmbeddingBatchSize).ToArray();
            var batchEmbeddings = await embeddingService.EmbedAsync(batch, cancellationToken);
            if (batchEmbeddings.Count != batch.Length)
            {
                throw new EmbeddingProviderException(
                    "The embedding provider returned an incomplete embeddings response.",
                    System.Net.HttpStatusCode.BadGateway);
            }

            embeddings.AddRange(batchEmbeddings);
        }

        var documentId = Guid.NewGuid();
        store.AddDocument(documentId, safeFileName, chunks, embeddings);
        return new UploadDocumentResponse(documentId, safeFileName, chunks.Count);
    }
}
