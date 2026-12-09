# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this is

MetroRag is a .NET 10 RAG API that answers questions about travelling on the Copenhagen Metro using only an indexed document corpus, and returns validated citations. The project is built step by step (code comments refer to "blokke"; e.g. the in-memory vector store is due to be swapped for Azure AI Search in "blok 5").

## Commands

SDK is pinned via `global.json` (10.0.400, rollForward latestFeature). Solution file is `MetroRag.slnx`.

```bash
dotnet build                                   # build everything
dotnet test                                    # all tests (what CI runs, in Release)
dotnet test tests/MetroRag.Core.Tests          # one test project
dotnet test --filter "FullyQualifiedName~AskEndpointTests.Invented_source_numbers_are_dropped"   # single test
dotnet run --project src/MetroRag.Api --launch-profile http   # API on http://localhost:5185
```

CI (`.github/workflows/ci.yml`) runs restore → build Release → test on ubuntu for pushes to main and PRs. Tests must pass without Azure credentials.

Manual requests live in `http/api.http` (search, ask, empty question, `/openapi/v1.json`). `http-client.private.env.json` is gitignored.

## Configuration

- `AzureOpenAI:Endpoint`, `EmbeddingDeployment` (text-embedding-3-small), `ChatDeployment` (gpt-4.1-mini) are in `appsettings.json`. `AzureOpenAI:ApiKey` comes from user secrets (`dotnet user-secrets set "AzureOpenAI:ApiKey" ... --project src/MetroRag.Api`), never from committed files.
- `Answering:Top` / `Answering:MinScore` bind to `AnswerOptions`.
- `Ingestion:OnStartup` and `Ingestion:DataDirectory` are set only in `launchSettings.json` (`../../data/raw`, relative to the API project's content root). They are off in tests.
- The corpus in `data/raw/` (`.md`/`.txt` files; file name without extension = document id) is gitignored, so it is not present in CI or fresh clones.

## Architecture

Two projects: `MetroRag.Core` (pure logic, depends only on `Microsoft.Extensions.AI` and `Microsoft.Extensions.VectorData` abstractions) and `MetroRag.Api` (minimal API in a single `Program.cs` that wires concrete providers). Keep Core provider-agnostic; Azure/OpenAI and concrete vector store packages belong in the Api project.

Pipeline:

1. **Ingestion** (`IngestionService`): `TextChunker` splits on blank lines into chunks of max 1200 chars with 200-char word-aligned overlap, embeds all chunks of a document in one batch call, and upserts `ChunkRecord`s (id `"{documentId}-{index}"`, 1536-dim cosine vector) into the `"chunks"` collection. Runs at startup from `Program.cs` when enabled.
2. **Retrieval** (`Retriever.SearchAsync`): embeds the query and does vector search. It calls `EnsureCollectionExistsAsync` first so an empty store returns no hits instead of throwing.
3. **Answering** (`AnswerService.AskAsync`): filters hits below `MinScore`; if none remain it returns the "not found" answer **without calling the model**. Otherwise it sends numbered sources (`[1] (dokument: id)`) plus a Danish system prompt and requests structured output via `GetResponseAsync<ModelAnswer>` (temperature 0). Source numbers the model returns are validated against what was actually sent; out-of-range numbers are dropped, and if no valid citation remains (or `answered` is false) the answer is replaced with the fixed "Det fremgår ikke af de kilder, jeg har adgang til." text. Keep these guarantees when changing the flow; the integration tests assert them.

Endpoints: `GET /health`, `GET /search?q=` (top 3 raw hits), `POST /ask` (`AskRequest { Question }` → `AskResult`, 400 ValidationProblem on empty question), OpenAPI in Development.

DI notes: `AzureOpenAIClient` is registered via a factory so it is only built on first use; this lets the app (and tests) start without a key. Everything is a singleton.

## Testing

- `MetroRag.Core.Tests`: unit tests (xUnit), currently for `TextChunker`.
- `MetroRag.Api.Tests`: integration tests through `RagApiFactory` (`WebApplicationFactory<Program>`), which replaces `IChatClient` with `FakeChatClient` (returns the JSON set in `NextResponse`, records `CallCount`/`LastMessages`) and the embedding generator with `FakeEmbeddingGenerator` (same unit vector for all text, so every chunk scores 1.0). Tests index documents directly via `IngestionService` and create a new factory per test for isolation. `Program` is exposed with `public partial class Program;` for this.

## Conventions

- User-facing strings, prompts, code comments and test data are in Danish; identifiers and test method names are in English.
- C# with nullable and implicit usings enabled, primary constructors, `sealed` classes/records.
