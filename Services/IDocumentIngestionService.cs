using AtlasWeb.Contracts;

namespace AtlasWeb.Services;

public interface IDocumentIngestionService
{
    Task<UploadDocumentResponse> IngestAsync(
        string fileName,
        long fileLength,
        Stream stream,
        CancellationToken cancellationToken);
}
