using AtlasWeb.Contracts;
using AtlasWeb.Exceptions;
using AtlasWeb.Services;
using Microsoft.AspNetCore.Mvc;

namespace AtlasWeb.Controllers;

[ApiController]
[Route("api/search")]
public sealed class SearchController(
    IDocumentSearchService searchService,
    ILogger<SearchController> logger) : ControllerBase
{
    private const int DefaultTopK = 5;
    private const int MaximumTopK = 100;
    private const int MaximumQueryLength = 8000;

    [HttpPost]
    [ProducesResponseType<SearchResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<SearchResponse>> Search(
        [FromBody] SearchRequest? request,
        CancellationToken cancellationToken)
    {
        if (request is null ||
            string.IsNullOrWhiteSpace(request.Query) ||
            request.Query.Length > MaximumQueryLength)
        {
            return BadRequest(new ProblemDetails
            {
                Detail = $"The search query must contain between 1 and {MaximumQueryLength} characters."
            });
        }

        var topK = request.TopK ?? DefaultTopK;
        if (topK is < 1 or > MaximumTopK)
        {
            return BadRequest(new ProblemDetails { Detail = $"topK must be between 1 and {MaximumTopK}." });
        }

        try
        {
            return Ok(await searchService.SearchAsync(request.Query, topK, cancellationToken));
        }
        catch (EmbeddingProviderException exception)
        {
            logger.LogWarning("Document search failed: {Failure}", exception.Message);
            return StatusCode((int)exception.StatusCode, new ProblemDetails
            {
                Status = (int)exception.StatusCode,
                Detail = "The search could not be completed by the embedding service."
            });
        }
    }
}
