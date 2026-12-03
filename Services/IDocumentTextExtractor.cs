namespace AtlasWeb.Services;

public interface IDocumentTextExtractor
{
    string ExtractText(Stream stream, string fileName);
}
