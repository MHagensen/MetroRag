using Microsoft.Extensions.AI;
using Microsoft.Extensions.VectorData;

namespace MetroRag.Core.Ingestion;

public sealed class IngestionService(
    TextChunker chunker,
    IEmbeddingGenerator<string, Embedding<float>> embeddings,
    VectorStoreCollection<string, ChunkRecord> collection)
{
    public async Task<int> IngestAsync(string documentId, string text, CancellationToken ct = default)
    {
        var chunks = chunker.Chunk(documentId, text);
        if (chunks.Count == 0) return 0;

        // Ét kald for alle chunks i dokumentet. Det er hurtigere og billigere end ét pr. chunk.
        var vectors = await embeddings.GenerateAsync(chunks.Select(c => c.Text), cancellationToken: ct);

        var records = chunks.Zip(vectors, (chunk, vector) => new ChunkRecord
        {
            Id = $"{chunk.DocumentId}-{chunk.Index}",
            DocumentId = chunk.DocumentId,
            ChunkIndex = chunk.Index,
            Text = chunk.Text,
            Embedding = vector.Vector
        }).ToList();

        await collection.EnsureCollectionExistsAsync(ct);
        await collection.UpsertAsync(records, ct);
        return records.Count;
    }
}