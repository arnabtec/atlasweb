# Vector Document Ingestion and Search — Implementation Plan

## Current state

The project is a .NET 10 ASP.NET Core Web API with controller routing, Swagger, and a single sample controller. It has no document, embedding, vector-store, or test-project infrastructure. `appsettings.json` currently contains logging and host settings only.

## Proposed design

1. **Contracts and domain**
   - Add request/response types for upload results and search.
   - Represent an indexed document chunk with a stable document ID, filename, chunk index, text, and embedding vector.
2. **Text extraction and chunking**
   - Implement a text extraction abstraction for `.txt`, `.md`, `.pdf`, and `.docx`.
   - Implement a deterministic sliding-window chunker with 500-character chunks and 50-character overlap; reject whitespace-only extracted content.
   - Select and document compatible PDF/Word extraction libraries before adding dependencies.
3. **Embeddings**
   - Add an Azure OpenAI embeddings client behind an application abstraction.
   - Configure endpoint, embedding deployment, and credentials through secure configuration; validate required settings and surface provider errors.
   - Submit chunk embeddings in bounded batches to avoid one network request per chunk.
4. **In-memory index and search**
   - Add a singleton in-memory store for chunks and vectors.
   - Embed each chunk and query through the same provider/deployment.
   - Rank query results by cosine similarity, return top 5 by default, and reject incompatible vector dimensions rather than producing invalid scores.
   - Stage an upload's extracted chunks and vectors before adding them to the store to avoid partial indexing on failure.
5. **API**
   - Add document-ingestion and search controllers with input validation and explicit error responses.
   - Configure multipart upload handling with the proposed 10 MiB file limit.
   - Limit search queries to 8,000 characters and `topK` to 1–100 (default 5).
6. **Verification**
   - Add focused automated tests for chunk boundaries/overlap, file validation/extraction, indexing atomicity, cosine ranking/top-K, empty-store behavior, and API validation/provider failures.
   - Use a fake embedding client in tests; do not require live Azure credentials.
   - Build the solution and document the required runtime configuration and the volatile nature of the in-memory store.

## Likely areas changed

- `Program.cs` for dependency registration and options validation.
- `Controllers/` for the two API operations.
- New domain, application, and infrastructure types for extraction, chunking, embeddings, and memory storage.
- `AtlasWeb.csproj` only for approved document-extraction and Azure OpenAI dependencies.
- A new test project and `specs/vector-document-search/` documentation.

## Approved decisions

- Accept `.txt`, `.md`, `.pdf`, and `.docx`.
- Use 500-character chunks with 50-character overlap.
- Use cosine similarity and return 5 results by default; limit `topK` to 1–100.
- Limit uploaded files to 10 MiB and search queries to 8,000 characters.
- Read endpoint, deployment, and credentials from configuration; keep the API key out of committed configuration.
- Keep the vector index process-local and non-durable.
- Use PdfPig for PDF extraction and Open XML SDK for DOCX extraction.

## Risks

- PDF and DOCX extraction requires third-party dependencies and may not preserve layout or tables; OCR is out of scope.
- Embedding calls add latency and can fail partway through a document; indexing must be atomic from the API user's perspective.
- The in-memory index grows with uploads and is cleared on restart; it is suitable only for this initial in-process implementation.
