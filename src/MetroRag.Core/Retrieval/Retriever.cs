using MetroRag.Core.Ingestion;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.VectorData;

namespace MetroRag.Core.Retrieval;

public sealed record RetrievedChunk(string DocumentId, int ChunkIndex, string Text, double Score);

public sealed class Retriever(
    IEmbeddingGenerator<string, Embedding<float>> embeddings,
    VectorStoreCollection<string, ChunkRecord> collection)
{
    public async Task<IReadOnlyList<RetrievedChunk>> SearchAsync(string query, int top = 3, CancellationToken ct = default)
    {
        var vector = await embeddings.GenerateVectorAsync(query, cancellationToken: ct);

        var results = new List<RetrievedChunk>();
        await foreach (var hit in collection.SearchAsync(vector, top, cancellationToken: ct))
        {
            results.Add(new RetrievedChunk(hit.Record.DocumentId, hit.Record.ChunkIndex, hit.Record.Text, hit.Score ?? 0));
        }
        return results;
    }
}