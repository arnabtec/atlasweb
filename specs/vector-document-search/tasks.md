# Vector Document Ingestion and Search — Tasks

Status: implementation complete. Build passed; runtime test and API execution were blocked by the machine's Application Control policy.

## Implementation

- [x] Confirm the specification and proposed limits/defaults.
- [x] Add domain types, API contracts, and validated configuration.
- [x] Implement text extraction for the approved upload formats.
- [x] Implement focused tests for 500-character sliding-window chunking with 50-character overlap.
- [x] Implement the Azure OpenAI embedding client and secure configuration.
- [x] Implement the in-memory index and cosine-similarity search.
- [x] Add upload and search endpoints with validation and explicit errors.
- [x] Add focused automated tests using a fake embedding client.
- [x] Build the solution and test project with no warnings or errors.
- [ ] Execute automated tests — blocked: Windows Application Control prevented loading the test assembly (`0x800711C7`).
- [ ] Run API smoke check — blocked: Windows Application Control prevented loading the API assembly (`0x800711C7`).
- [x] Document configuration and in-memory persistence limitations.
