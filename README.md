# MetroRag
# Metro RAG

A small retrieval-augmented generation (RAG) API that answers questions about travelling with the Copenhagen Metro — **with citations to the source documents it used**, and an explicit "I don't know" when the sources don't cover the question.

Built in ASP.NET Core (.NET 10) on Azure OpenAI and Azure AI Search, with keyless authentication via Microsoft Entra ID.

> **Status: work in progress.** Milestone 1 (a working vertical slice running against real Azure services) is done. Hosting in Azure, CI/CD deployment, monitoring and tool calling are next — see [Roadmap](#roadmap).

---

## What it does

```http
POST /ask
Content-Type: application/json

{ "question": "Må jeg tage cyklen med i metroen om morgenen?" }
```

```json
{
  "answered": true,
  "answer": "Nej, du må ikke tage din cykel med i Metroen på hverdage mellem kl. 7.00 og 9.00.",
  "citations": [
    {
      "number": 1,
      "documentId": "regler_for_cykler",
      "chunkIndex": 0,
      "excerpt": "Regler for cykler og løbehjul\n\nDu må gerne tage din cykel eller et større løbehjul med i Metroen – dog ikke på hverdage mellem kl. 7.00 og 9.00 …"
    }
  ]
}
```

A question the sources can't answer returns `"answered": false` and no citations — without calling the language model at all.

The corpus is a handful of public documents from Metroselskabet and the joint Danish travel regulations. The documents themselves are not in this repository; see [`data/sources.md`](data/sources.md).

---

## Architecture

```mermaid
flowchart LR
    Client["Client<br/>(.http file / curl)"] -->|"POST /ask"| Endpoints

    subgraph Api["MetroRag.Api — ASP.NET Core"]
        Endpoints["/ask · /search · /health"]
    end

    subgraph Core["MetroRag.Core — no Azure dependencies"]
        Answer["AnswerService"]
        Retriever["Retriever"]
        Ingestion["IngestionService<br/>+ TextChunker"]
    end

    Endpoints --> Answer --> Retriever
    Retriever -->|"embed question"| Emb[("Azure OpenAI<br/>text-embedding-3-small")]
    Retriever -->|"vector search"| Search[("Azure AI Search<br/>index: chunks")]
    Answer -->|"structured output"| Chat[("Azure OpenAI<br/>gpt-4.1-mini")]
    Ingestion --> Emb
    Ingestion --> Search

    Entra["Microsoft Entra ID<br/>DefaultAzureCredential"] -.->|"token, no keys"| Emb
    Entra -.-> Search
    Entra -.-> Chat
```

### How `/ask` works

1. **Retrieve** — the question is embedded and the top 5 chunks are fetched from Azure AI Search.
2. **Filter** — chunks below a minimum similarity score (0.5) are discarded. If nothing is left, the API answers "not in the sources" **without calling the model**.
3. **Generate** — the question and the remaining chunks, numbered `[1]..[n]`, are sent to `gpt-4.1-mini` with a system prompt that restricts it to the sources.
4. **Structured output** — the model must answer in a JSON schema: `{ answered, answer, sources: [1, 3] }`. The schema is enforced by the API, not requested in prose.
5. **Validate** — only source numbers that were actually sent are kept and mapped to document and chunk. **No valid source, no answer.**

### Project structure

```
src/
  MetroRag.Api/          Minimal API, DI registration, Azure clients, startup ingestion
  MetroRag.Core/
    Ingestion/           TextChunker, IngestionService, ChunkRecord (index schema)
    Retrieval/           Retriever
    Answering/           AnswerService, prompt, result contract
tests/
  MetroRag.Core.Tests/   Unit tests for chunking
  MetroRag.Api.Tests/    Integration tests with WebApplicationFactory and fakes
```

`MetroRag.Core` depends only on abstractions (`IChatClient`, `IEmbeddingGenerator`, `VectorStoreCollection`) from `Microsoft.Extensions.AI` and `Microsoft.Extensions.VectorData`. The API project decides the concrete implementations. Switching from an in-memory vector store to Azure AI Search changed one registration in `Program.cs` and nothing in Core.

---

## Key decisions

| Decision | Why | Alternative considered |
| --- | --- | --- |
| **.NET 10 (LTS)** | Long-term support; what an organisation would run in production. | .NET 11 (STS) |
| **Minimal APIs with `TypedResults`** | `Results<Ok<AskResult>, ValidationProblem>` makes both responses part of the type, so the OpenAPI contract can't drift from the code. | Controllers |
| **`Microsoft.Extensions.AI` + `VectorData`** | Provider-neutral abstractions: the same code runs against Azure, in-memory stores and test fakes. | Semantic Kernel, Agent Framework |
| **Citations by number, validated in code** | The model only sees `[1]..[n]` and answers with numbers; the API maps them to documents. The model cannot invent a source. | Letting the model return document ids |
| **"No valid source, no answer"** | An answer without a valid citation is treated as unanswered. This is the main guard against hallucination. | Trusting the model's `answered` flag |
| **Minimum score 0.5** | Measured on this corpus: a relevant question scored **0.74**, an unrelated question in the same domain **0.39**. Needs proper calibration (see Roadmap). | Relying on the prompt alone |
| **Temperature 0** | Same question, same answer — this is a lookup, not creative writing. | Default temperature |
| **Keyless authentication** | `DefaultAzureCredential` uses `az login` locally and a managed identity in Azure. No secrets in code, config or CI. Roles are scoped to individual resources. | API keys in user secrets (used briefly, then removed) |
| **Azure AI Search, Free tier** | Free, persistent, and the natural Azure choice for vector search. 50 MB is plenty for this corpus. | pgvector, Cosmos DB |
| **Paragraph-based chunking, 1 200 chars, 200 overlap** | Paragraphs keep one point together; overlap protects points that cross a boundary. | Fixed-size chunks, heading-based splitting |
| **Source documents not committed** | They are Metroselskabet's and Rejsekort's texts, not mine. The repo links to them with a retrieval date instead. | Committing the files |

---

## Testing

```bash
dotnet test
```

**12 tests, ~2 seconds, no Azure access needed** — they run on every push in GitHub Actions.

The integration tests start the real API in memory with `WebApplicationFactory` and replace the three external dependencies with fakes: a chat client that returns a scripted JSON answer, an embedding generator that returns a constant vector, and an in-memory vector store. Each test covers one rule from the design:

| Test | Rule |
| --- | --- |
| `Relevant_source_gives_answer_with_citation` | Happy path; sources are sent to the model numbered |
| `Invented_source_numbers_are_dropped` | The model cannot invent a source |
| `Answer_without_valid_source_is_not_answered` | No valid source, no answer |
| `No_relevant_sources_means_model_is_not_called` | No LLM call without relevant sources |
| `Empty_question_returns_400` | API contract validation |

These tests check **our logic**, not answer quality. Whether the model answers *well* is an evaluation question, planned separately.

---

## Running locally

**Prerequisites**

- .NET 10 SDK
- Azure CLI, signed in with `az login`
- An Azure OpenAI (Foundry) resource with a chat deployment and a `text-embedding-3-small` deployment
- An Azure AI Search service with *API access control* set to allow role-based access
- Your user assigned these roles:
  - `Cognitive Services OpenAI User` on the Foundry resource
  - `Search Index Data Contributor` and `Search Service Contributor` on the search service

**Configure** endpoints and deployment names in `src/MetroRag.Api/appsettings.json`. There are no keys to configure.

**Index the documents** — download them as described in [`data/sources.md`](data/sources.md) into `data/raw/`, set `Ingestion__OnStartup` to `"true"` in `Properties/launchSettings.json`, start the API once, then set it back to `"false"`. The index persists in Azure AI Search.

**Try it** — run the requests in `src/MetroRag.Api/MetroRag.Api.http`. The OpenAPI document is served at `/openapi/v1.json` in Development.

---

## Limitations and what I would do in production

- **Hybrid search and semantic ranking.** Pure vector search can miss exact terms like section numbers or "zone 3". Production would combine vector and keyword search (the semantic ranker is not available on the Free tier).
- **Chunking by headings.** The current chunker can put two topics in one chunk (bikes and prams share one today), which dilutes the vector. Splitting on headings would keep sections cleaner.
- **EU data boundary.** The chat model runs as *Global Standard* because newer models and Data Zone deployments had no quota on a trial subscription. Production for a Danish public company would use a *Data Zone (EU)* deployment.
- **Least privilege at runtime.** The retriever currently ensures the index exists, which requires `Search Service Contributor`. At runtime the API should only need `Search Index Data Reader`; index creation belongs in ingestion or infrastructure. To be fixed when the app gets its own managed identity.
- **Ingestion as a separate job.** Startup ingestion behind a flag is fine for a prototype; production would run it as a pipeline or scheduled job.
- **PDF parsing.** Out of scope; PDFs were converted to text by hand.
- **No end-user authentication or rate limiting** on the API.
- **Corpus freshness.** Answers are only as current as the retrieval date in `data/sources.md`.

---

## Roadmap

- [x] Vertical slice: chunking, embeddings, vector search, `/ask` with validated citations, tests, CI
- [x] Azure AI Search and keyless authentication
- [ ] Host on Azure Container Apps with Bicep and a managed identity
- [ ] Deploy from GitHub Actions using OIDC (no secrets in GitHub)
- [ ] OpenTelemetry to Application Insights: latency and token usage per question
- [ ] Tool calling: let the model decide when to search, compared with always-retrieve
- [ ] A small evaluation set (10 questions with expected sources) to calibrate the score threshold

---

## Lessons learned along the way

- Several AI packages have been renamed recently (e.g. the Semantic Kernel vector store connectors moved to `CommunityToolkit.VectorData.*`), so many online samples are out of date.
- `dotnet add package` picks the newest version, which after the .NET 11 release meant packages that only target `net11.0`. Pinning `--version 10.*` fixed it.
- Assigning Azure roles from the CLI requires MFA.
- `DefaultAzureCredential` couldn't find the Azure CLI from the IDE because the IDE had been started before the CLI was installed and had a stale `PATH`.
- A test with an empty vector store caught a bug that manual testing never hit, because manual runs always had documents indexed.

---

## License

The code is released under the [MIT License](LICENSE).

The license does not cover the document corpus. The texts in `data/raw/` come from Metroselskabet (m.dk), are not included in this repository, and must be fetched from the sources listed in `data/sources.md`.
