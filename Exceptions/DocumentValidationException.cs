namespace AtlasWeb.Exceptions;

public sealed class DocumentValidationException(string message, Exception? innerException = null)
    : Exception(message, innerException);
