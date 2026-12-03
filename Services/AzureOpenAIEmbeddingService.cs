using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using AtlasWeb.Configuration;
using AtlasWeb.Exceptions;
using Microsoft.Extensions.Options;

namespace AtlasWeb.Services;

public sealed class AzureOpenAIEmbeddingService(
    HttpClient httpClient,
    IOptions<AzureOpenAIOptions> options) : IEmbeddingService
{
    private const int BatchSize = 64;

    public async Task<IReadOnlyList<float[]>> EmbedAsync(
        IReadOnlyList<string> inputs,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inputs);

        if (inputs.Count == 0)
        {
            return [];
        }

        var settings = GetValidatedSettings();
        var embeddings = new float[inputs.Count][];

        for (var offset = 0; offset < inputs.Count; offset += BatchSize)
        {
            var count = Math.Min(BatchSize, inputs.Count - offset);
            var batch = inputs.Skip(offset).Take(count).ToArray();
            var requestUri = BuildRequestUri(settings);

            using var request = new HttpRequestMessage(HttpMethod.Post, requestUri);
            request.Headers.Add("api-key", settings.ApiKey);
            request.Content = JsonContent.Create(new EmbeddingRequest(batch));

            HttpResponseMessage response;
            try
            {
                response = await httpClient.SendAsync(request, cancellationToken);
            }
            catch (HttpRequestException exception)
            {
                throw new EmbeddingProviderException(
                    "The Azure OpenAI embeddings request failed.",
                    HttpStatusCode.BadGateway,
                    exception);
            }
            catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
            {
                throw new EmbeddingProviderException(
                    "The Azure OpenAI embeddings request timed out.",
                    HttpStatusCode.BadGateway,
                    exception);
            }

            using (response)
            {
                if (!response.IsSuccessStatusCode)
                {
                    throw new EmbeddingProviderException(
                        $"Azure OpenAI returned HTTP {(int)response.StatusCode} for the embeddings request.",
                        HttpStatusCode.BadGateway);
                }

                EmbeddingResponse? result;
                try
                {
                    result = await response.Content.ReadFromJsonAsync<EmbeddingResponse>(
                        cancellationToken: cancellationToken);
                }
                catch (HttpRequestException exception)
                {
                    throw new EmbeddingProviderException(
                        "The Azure OpenAI embeddings response could not be read.",
                        HttpStatusCode.BadGateway,
                        exception);
                }
                catch (JsonException exception)
                {
                    throw new EmbeddingProviderException(
                        "Azure OpenAI returned an invalid embeddings response.",
                        HttpStatusCode.BadGateway,
                        exception);
                }

                if (result?.Data is null || result.Data.Length != count)
                {
                    throw new EmbeddingProviderException(
                        "Azure OpenAI returned an incomplete embeddings response.",
                        HttpStatusCode.BadGateway);
                }

                var batchEmbeddings = new float[count][];
                foreach (var item in result.Data)
                {
                    if (item is null ||
                        item.Index < 0 ||
                        item.Index >= count ||
                        batchEmbeddings[item.Index] is not null)
                    {
                        throw new EmbeddingProviderException(
                            "Azure OpenAI returned invalid embedding indexes.",
                            HttpStatusCode.BadGateway);
                    }

                    var embedding = item.Embedding;
                    if (embedding is null)
                    {
                        throw new EmbeddingProviderException(
                            "Azure OpenAI returned an invalid embedding vector.",
                            HttpStatusCode.BadGateway);
                    }

                    ValidateEmbedding(embedding);
                    batchEmbeddings[item.Index] = embedding;
                }

                Array.Copy(batchEmbeddings, 0, embeddings, offset, count);
            }
        }

        return embeddings;
    }

    private AzureOpenAIOptions GetValidatedSettings()
    {
        var settings = options.Value;
        if (!Uri.TryCreate(settings.Endpoint, UriKind.Absolute, out var endpoint) ||
            endpoint.Scheme != Uri.UriSchemeHttps ||
            string.IsNullOrWhiteSpace(settings.DeploymentName) ||
            string.IsNullOrWhiteSpace(settings.ApiKey) ||
            string.IsNullOrWhiteSpace(settings.ApiVersion))
        {
            throw new EmbeddingProviderException(
                "Azure OpenAI endpoint, deployment name, API version, and API key must be configured.",
                HttpStatusCode.ServiceUnavailable);
        }

        return settings;
    }

    private static Uri BuildRequestUri(AzureOpenAIOptions settings)
    {
        var endpoint = settings.Endpoint.TrimEnd('/');
        var deployment = Uri.EscapeDataString(settings.DeploymentName);
        var apiVersion = Uri.EscapeDataString(settings.ApiVersion);
        return new Uri(
            $"{endpoint}/openai/deployments/{deployment}/embeddings?api-version={apiVersion}",
            UriKind.Absolute);
    }

    private static void ValidateEmbedding(float[]? embedding)
    {
        if (embedding is null ||
            embedding.Length == 0 ||
            embedding.Any(value => !float.IsFinite(value)) ||
            embedding.All(value => value == 0))
        {
            throw new EmbeddingProviderException(
                "Azure OpenAI returned an invalid embedding vector.",
                HttpStatusCode.BadGateway);
        }
    }

    private sealed record EmbeddingRequest([property: JsonPropertyName("input")] string[] Input);

    private sealed class EmbeddingResponse
    {
        [JsonPropertyName("data")]
        public EmbeddingData[]? Data { get; init; }
    }

    private sealed class EmbeddingData
    {
        [JsonPropertyName("index")]
        public int Index { get; init; }

        [JsonPropertyName("embedding")]
        public float[]? Embedding { get; init; }
    }
}
