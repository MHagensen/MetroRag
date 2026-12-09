using Microsoft.Extensions.AI;

namespace MetroRag.Api.Tests.Fakes;

// Giver den samme vektor for al tekst. Så får alle chunks score 1,0,
// og søgningen finder altid alt. Vi tester vores logik, ikke søgekvaliteten.
public sealed class FakeEmbeddingGenerator : IEmbeddingGenerator<string, Embedding<float>>
{
    public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
        IEnumerable<string> values,
        EmbeddingGenerationOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var embeddings = values.Select(_ => new Embedding<float>(UnitVector())).ToList();
        return Task.FromResult(new GeneratedEmbeddings<Embedding<float>>(embeddings));
    }

    private static float[] UnitVector()
    {
        var vector = new float[1536];
        vector[0] = 1f;
        return vector;
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;
    public void Dispose() { }
}