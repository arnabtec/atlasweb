using System.Globalization;

namespace AtlasWeb.Services;

public sealed class TextChunker : ITextChunker
{
    public const int ChunkSize = 500;
    public const int Overlap = 50;

    public IReadOnlyList<string> Split(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        var elementStarts = StringInfo.ParseCombiningCharacters(text);
        var chunks = new List<string>();
        var step = ChunkSize - Overlap;

        for (var startElement = 0; startElement < elementStarts.Length; startElement += step)
        {
            var endElement = Math.Min(startElement + ChunkSize, elementStarts.Length);
            var startIndex = elementStarts[startElement];
            var endIndex = endElement < elementStarts.Length ? elementStarts[endElement] : text.Length;
            var chunk = text[startIndex..endIndex];

            if (!string.IsNullOrWhiteSpace(chunk))
            {
                chunks.Add(chunk);
            }

            if (endElement == elementStarts.Length)
            {
                break;
            }
        }

        return chunks;
    }
}
