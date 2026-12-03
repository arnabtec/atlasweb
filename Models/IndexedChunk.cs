namespace AtlasWeb.Models;

public sealed record IndexedChunk(
    Guid DocumentId,
    string FileName,
    int ChunkIndex,
    string Text,
    float[] Embedding);
