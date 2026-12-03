# Vector Document Ingestion and Search

## Status

Approved and implemented. The implementation and validation results are recorded in `tasks.md`.

## Problem

AtlasWeb currently exposes only a sample weather endpoint. It needs a small document pipeline that can extract document text, split it into chunks, create embeddings with Azure OpenAI, retain those chunks and vectors in memory, and find relevant chunks for a query.

## Goals

- Accept document uploads and extract text from `.txt`, `.md`, `.pdf`, and `.docx` files.
- Split extracted text into sliding-window chunks of 500 characters with 50 characters of overlap.
- Create one Azure OpenAI embedding for each chunk and retain its text and source metadata with the vector in process memory.
- Embed search queries and return the most similar stored chunks.
- Expose the ingestion and search operations through the ASP.NET Core API.

## Non-goals

- Durable storage, persistence across restarts, or distributed/shared storage.
- Authentication/authorization, user or tenant isolation, and document deletion.
- OCR for scanned PDFs, HTML or image extraction, or arbitrary file formats.
- Chat/completions, answer generation, reranking, or external vector databases.

## Proposed API behavior

- `POST /api/documents` accepts one multipart file upload. On success, it returns a document ID, original filename, and number of chunks stored.
- `POST /api/search` accepts a non-empty query and an optional result count. It returns matching chunk text, source document metadata, and similarity scores, ordered from most to least similar.
- Search uses cosine similarity and defaults to the top 5 results. An empty store returns an empty result list.
- Search queries are limited to 8,000 characters; `topK` may be set from 1 to 100.
- Unsupported, empty, or oversized uploads and invalid search requests return clear client errors. The proposed upload size limit is 10 MiB.
- Embedding-provider failures are surfaced as service errors; failed ingestion must not leave a partially indexed document in memory.

## Configuration and constraints

- Use an Azure OpenAI endpoint and embedding deployment name supplied through configuration.
- Load credentials from environment variables, user secrets, or another secure configuration provider; never commit secrets.
- Configure `AzureOpenAI:Endpoint`, `AzureOpenAI:DeploymentName`, and `AzureOpenAI:ApiVersion`; provide the key as `AzureOpenAI:ApiKey` through a secure configuration provider.
- Keep document content and vectors in process memory. They are lost when the service restarts.
- Keep the feature compatible with the existing .NET 10 ASP.NET Core application.

For local development, use `dotnet user-secrets set "AzureOpenAI:Endpoint" "<resource endpoint>"`, `dotnet user-secrets set "AzureOpenAI:DeploymentName" "<embedding deployment>"`, and `dotnet user-secrets set "AzureOpenAI:ApiKey" "<key>"` rather than adding credentials to `appsettings.json`. In hosted environments, provide the equivalent `AzureOpenAI__Endpoint`, `AzureOpenAI__DeploymentName`, and `AzureOpenAI__ApiKey` environment variables.

## Acceptance criteria

1. A valid `.txt`, `.md`, `.pdf`, or `.docx` upload is parsed, chunked at the specified size and overlap, embedded, and indexed with source filename and chunk metadata.
2. Invalid, empty, unsupported, or over-limit uploads receive a clear client error and do not create an index entry.
3. Missing Azure OpenAI configuration and provider/API failures are reported explicitly; no secrets are exposed in responses or logs.
4. A valid search query is embedded and returns up to the requested number of stored chunks in descending cosine-similarity order with their source metadata and scores.
5. Search with no indexed documents returns an empty list without calling the embedding service.
6. The in-memory index and API behave as specified under focused automated tests, and the project builds successfully.
