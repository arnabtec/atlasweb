using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Net.Http.Json;
using AtlasWeb.Configuration;
using AtlasWeb.Controllers;
using AtlasWeb.Contracts;
using AtlasWeb.Exceptions;
using AtlasWeb.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.AspNetCore.Mvc;

namespace AtlasWeb.Tests;

public sealed class VectorPipelineTests
{
    [Fact]
    public void TextChunker_Uses500CharactersAnd50CharacterOverlap()
    {
        var chunker = new TextChunker();
        var exactSizeText = new string('a', TextChunker.ChunkSize);
        var longerText = new string('b', TextChunker.ChunkSize + 1);

        var exactSizeChunks = chunker.Split(exactSizeText);
        var longerChunks = chunker.Split(longerText);

        Assert.Single(exactSizeChunks);
        Assert.Equal(exactSizeText, exactSizeChunks[0]);
        Assert.Equal(2, longerChunks.Count);
        Assert.Equal(TextChunker.ChunkSize, longerChunks[0].Length);
        Assert.Equal(TextChunker.Overlap + 1, longerChunks[1].Length);
        Assert.Equal(longerChunks[0][^TextChunker.Overlap..], longerChunks[1][..TextChunker.Overlap]);
    }

    [Fact]
    public void TextChunker_DoesNotSplitUnicodeTextElements()
    {
        var text = new string('a', TextChunker.ChunkSize - 1) + "e\u0301z";
        var chunks = new TextChunker().Split(text);

        Assert.Equal(2, chunks.Count);
        Assert.EndsWith("e\u0301", chunks[0], StringComparison.Ordinal);
        Assert.StartsWith("e\u0301", chunks[1], StringComparison.Ordinal);
    }

    [Fact]
    public void DocumentTextExtractor_ReadsUtf8Text()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("Atlas document"));

        var result = new DocumentTextExtractor().ExtractText(stream, "notes.TXT");

        Assert.Equal("Atlas document", result);
    }

    [Fact]
    public void DocumentTextExtractor_RejectsUnsupportedFormat()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("content"));

        Assert.Throws<DocumentValidationException>(
            () => new DocumentTextExtractor().ExtractText(stream, "notes.rtf"));
    }

    [Fact]
    public void DocumentTextExtractor_RejectsPdfWithoutPdfHeader()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("not a pdf"));

        Assert.Throws<DocumentValidationException>(
            () => new DocumentTextExtractor().ExtractText(stream, "notes.pdf"));
    }

    [Fact]
    public async Task DocumentIngestionService_DoesNotIndexPartialDocumentWhenEmbeddingBatchFails()
    {
        var store = new InMemoryDocumentStore();
        var embeddings = new FakeEmbeddingService(failOnCall: 2);
        var text = new string('x', (64 * (TextChunker.ChunkSize - TextChunker.Overlap)) + 1);
        var ingestion = new DocumentIngestionService(
            new FakeTextExtractor(text),
            new TextChunker(),
            embeddings,
            store);

        await Assert.ThrowsAsync<EmbeddingProviderException>(() =>
            ingestion.IngestAsync("large.txt", 1, Stream.Null, CancellationToken.None));

        Assert.Equal(2, embeddings.CallCount);
        Assert.Empty(store.GetChunks());
    }

    [Fact]
    public async Task DocumentSearchService_ReturnsMostSimilarChunkFirst()
    {
        var store = new InMemoryDocumentStore();
        var unrelatedId = Guid.NewGuid();
        var relevantId = Guid.NewGuid();
        store.AddDocument(unrelatedId, "other.txt", ["unrelated"], [[0f, 1f]]);
        store.AddDocument(relevantId, "relevant.txt", ["relevant"], [[1f, 0f]]);
        var embeddings = new FakeEmbeddingService();
        var search = new DocumentSearchService(store, embeddings);

        var response = await search.SearchAsync("query", 1, CancellationToken.None);

        var result = Assert.Single(response.Results);
        Assert.Equal(relevantId, result.DocumentId);
        Assert.Equal("relevant", result.Text);
        Assert.Equal(1d, result.Score);
    }

    [Fact]
    public async Task DocumentSearchService_DoesNotEmbedWhenIndexIsEmpty()
    {
        var embeddings = new FakeEmbeddingService();
        var search = new DocumentSearchService(new InMemoryDocumentStore(), embeddings);

        var response = await search.SearchAsync("query", 5, CancellationToken.None);

        Assert.Empty(response.Results);
        Assert.Equal(0, embeddings.CallCount);
    }

    [Fact]
    public async Task AzureOpenAIEmbeddingService_BatchesInputsAndPreservesResponseOrder()
    {
        var callCount = 0;
        using var httpClient = new HttpClient(new CallbackHandler(async (request, cancellationToken) =>
        {
            callCount++;
            Assert.Equal("https://example.openai.azure.com/openai/deployments/embed/embeddings?api-version=2024-10-21",
                request.RequestUri?.AbsoluteUri);
            Assert.Equal("test-key", request.Headers.GetValues("api-key").Single());

            var content = request.Content ?? throw new InvalidOperationException("Request body is missing.");
            var batch = await content.ReadFromJsonAsync<EmbeddingRequestForTest>(
                cancellationToken: cancellationToken);
            Assert.NotNull(batch);

            var data = Enumerable.Range(0, batch.Input.Length)
                .Reverse()
                .Select(index => new { index, embedding = new[] { (float)(index + 1), 1f } });
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent(
                    JsonSerializer.Serialize(new { data }),
                    Encoding.UTF8,
                    "application/json")
            };
        }));
        var service = new AzureOpenAIEmbeddingService(
            httpClient,
            Options.Create(new AzureOpenAIOptions
            {
                Endpoint = "https://example.openai.azure.com/",
                DeploymentName = "embed",
                ApiKey = "test-key"
            }));

        var result = await service.EmbedAsync(
            Enumerable.Range(0, 65).Select(index => $"input {index}").ToArray(),
            CancellationToken.None);

        Assert.Equal(2, callCount);
        Assert.Equal(65, result.Count);
        Assert.Equal(new[] { 1f, 1f }, result[0]);
        Assert.Equal(new[] { 64f, 1f }, result[63]);
        Assert.Equal(new[] { 1f, 1f }, result[64]);
    }

    [Fact]
    public async Task DocumentsController_RejectsMissingUpload()
    {
        var controller = new DocumentsController(
            new StubDocumentIngestionService(),
            NullLogger<DocumentsController>.Instance);

        var result = await controller.Upload(null, CancellationToken.None);

        Assert.Equal(
            StatusCodes.Status400BadRequest,
            Assert.IsType<BadRequestObjectResult>(result.Result).StatusCode);
    }

    [Fact]
    public async Task SearchController_RejectsEmptyQuery()
    {
        var controller = new SearchController(
            new StubDocumentSearchService(),
            NullLogger<SearchController>.Instance);

        var result = await controller.Search(new SearchRequest { Query = " " }, CancellationToken.None);

        Assert.Equal(
            StatusCodes.Status400BadRequest,
            Assert.IsType<BadRequestObjectResult>(result.Result).StatusCode);
    }

    [Fact]
    public async Task SearchController_ReturnsServiceUnavailableForMissingEmbeddingConfiguration()
    {
        var controller = new SearchController(
            new StubDocumentSearchService(new EmbeddingProviderException(
                "Azure OpenAI configuration is missing.",
                System.Net.HttpStatusCode.ServiceUnavailable)),
            NullLogger<SearchController>.Instance);

        var result = await controller.Search(new SearchRequest { Query = "query" }, CancellationToken.None);

        var response = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, response.StatusCode);
        Assert.Equal(
            "The search could not be completed by the embedding service.",
            Assert.IsType<ProblemDetails>(response.Value).Detail);
    }

    private sealed class FakeTextExtractor(string text) : IDocumentTextExtractor
    {
        public string ExtractText(Stream stream, string fileName) => text;
    }

    private sealed class StubDocumentIngestionService : IDocumentIngestionService
    {
        public Task<UploadDocumentResponse> IngestAsync(
            string fileName,
            long fileLength,
            Stream stream,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class StubDocumentSearchService(Exception? exception = null) : IDocumentSearchService
    {
        public Task<SearchResponse> SearchAsync(string query, int topK, CancellationToken cancellationToken)
        {
            if (exception is not null)
            {
                throw exception;
            }

            return Task.FromResult(new SearchResponse([]));
        }
    }

    private sealed class FakeEmbeddingService(int? failOnCall = null) : IEmbeddingService
    {
        public int CallCount { get; private set; }

        public Task<IReadOnlyList<float[]>> EmbedAsync(
            IReadOnlyList<string> inputs,
            CancellationToken cancellationToken)
        {
            CallCount++;
            if (CallCount == failOnCall)
            {
                throw new EmbeddingProviderException(
                    "Embedding failed.",
                    System.Net.HttpStatusCode.BadGateway);
            }

            IReadOnlyList<float[]> result = inputs.Select(_ => new[] { 1f, 0f }).ToArray();
            return Task.FromResult(result);
        }
    }

    private sealed class CallbackHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => send(request, cancellationToken);
    }

    private sealed class EmbeddingRequestForTest
    {
        [JsonPropertyName("input")]
        public string[] Input { get; init; } = [];
    }
}
