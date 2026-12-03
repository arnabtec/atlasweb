namespace AtlasWeb.Services;

public interface ITextChunker
{
    IReadOnlyList<string> Split(string text);
}
