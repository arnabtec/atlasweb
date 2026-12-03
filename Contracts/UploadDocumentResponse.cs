namespace AtlasWeb.Contracts;

public sealed record UploadDocumentResponse(Guid DocumentId, string FileName, int ChunkCount);
