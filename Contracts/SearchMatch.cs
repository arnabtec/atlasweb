namespace AtlasWeb.Contracts;

public sealed record SearchMatch(
    Guid DocumentId,
    string FileName,
    int ChunkIndex,
    string Text,
    double Score);
