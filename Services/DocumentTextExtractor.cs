using System.Text;
using DocumentFormat.OpenXml.Packaging;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Exceptions;
using AtlasWeb.Exceptions;

namespace AtlasWeb.Services;

public sealed class DocumentTextExtractor : IDocumentTextExtractor
{
    public string ExtractText(Stream stream, string fileName)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        return Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".txt" or ".md" => ExtractPlainText(stream),
            ".pdf" => ExtractPdfText(stream),
            ".docx" => ExtractWordText(stream),
            _ => throw new DocumentValidationException("Only .txt, .md, .pdf, and .docx files are supported.")
        };
    }

    private static string ExtractPlainText(Stream stream)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, leaveOpen: true);
        return reader.ReadToEnd();
    }

    private static string ExtractPdfText(Stream stream)
    {
        using var buffer = CopyToSeekableStream(stream);

        if (!HasPdfHeader(buffer))
        {
            throw new DocumentValidationException("The uploaded file is not a valid PDF document.");
        }

        try
        {
            using var document = PdfDocument.Open(buffer);
            if (document.IsEncrypted)
            {
                throw new DocumentValidationException("Encrypted PDF documents are not supported.");
            }

            return string.Join(Environment.NewLine, document.GetPages().Select(page => page.Text));
        }
        catch (PdfDocumentFormatException exception)
        {
            throw new DocumentValidationException("The uploaded PDF could not be read.", exception);
        }
        catch (PdfDocumentStackDepthException exception)
        {
            throw new DocumentValidationException("The uploaded PDF could not be read.", exception);
        }
        catch (PdfDocumentEncryptedException exception)
        {
            throw new DocumentValidationException("Encrypted PDF documents are not supported.", exception);
        }
    }

    private static string ExtractWordText(Stream stream)
    {
        using var buffer = CopyToSeekableStream(stream);

        try
        {
            using var document = WordprocessingDocument.Open(buffer, false);
            return document.MainDocumentPart?.Document?.Body?.InnerText ?? string.Empty;
        }
        catch (OpenXmlPackageException exception)
        {
            throw new DocumentValidationException("The uploaded DOCX document could not be read.", exception);
        }
        catch (InvalidDataException exception)
        {
            throw new DocumentValidationException("The uploaded DOCX document could not be read.", exception);
        }
        catch (System.Xml.XmlException exception)
        {
            throw new DocumentValidationException("The uploaded DOCX document could not be read.", exception);
        }
    }

    private static MemoryStream CopyToSeekableStream(Stream stream)
    {
        var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        buffer.Position = 0;
        return buffer;
    }

    private static bool HasPdfHeader(Stream stream)
    {
        Span<byte> header = stackalloc byte[1024];
        var bytesRead = stream.Read(header);
        stream.Position = 0;
        return header[..bytesRead].IndexOf("%PDF-"u8) >= 0;
    }
}
