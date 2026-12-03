using AtlasWeb.Contracts;
using AtlasWeb.Exceptions;
using AtlasWeb.Services;
using Microsoft.AspNetCore.Mvc;

namespace AtlasWeb.Controllers;

[ApiController]
[Route("api/documents")]
public sealed class DocumentsController(
    IDocumentIngestionService ingestionService,
    ILogger<DocumentsController> logger) : ControllerBase
{
    private const long MultipartOverheadBytes = 64 * 1024;

    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(DocumentIngestionService.MaxFileSizeBytes + MultipartOverheadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = DocumentIngestionService.MaxFileSizeBytes + MultipartOverheadBytes)]
    [ProducesResponseType<UploadDocumentResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<UploadDocumentResponse>> Upload(
        IFormFile? file,
        CancellationToken cancellationToken)
    {
        if (file is null)
        {
            return BadRequest(new ProblemDetails { Detail = "A document file is required." });
        }

        try
        {
            await using var stream = file.OpenReadStream();
            var result = await ingestionService.IngestAsync(
                file.FileName,
                file.Length,
                stream,
                cancellationToken);
            return Ok(result);
        }
        catch (DocumentValidationException exception)
        {
            return BadRequest(new ProblemDetails { Detail = exception.Message });
        }
        catch (EmbeddingProviderException exception)
        {
            logger.LogWarning("Document ingestion failed: {Failure}", exception.Message);
            return StatusCode((int)exception.StatusCode, new ProblemDetails
            {
                Status = (int)exception.StatusCode,
                Detail = "The document could not be processed by the embedding service."
            });
        }
    }
}
