using System.Net;

namespace AtlasWeb.Exceptions;

public sealed class EmbeddingProviderException(string message, HttpStatusCode statusCode, Exception? innerException = null)
    : Exception(message, innerException)
{
    public HttpStatusCode StatusCode { get; } = statusCode;
}
