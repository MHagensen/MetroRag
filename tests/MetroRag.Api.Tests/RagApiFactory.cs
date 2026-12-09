using CommunityToolkit.VectorData.InMemory;
using MetroRag.Api.Tests.Fakes;
using MetroRag.Core.Ingestion;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.VectorData;

namespace MetroRag.Api.Tests;

public sealed class RagApiFactory : WebApplicationFactory<Program>
{
    public FakeChatClient Chat { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(new FakeEmbeddingGenerator());
            services.AddSingleton<IChatClient>(Chat);
            services.AddSingleton<VectorStoreCollection<string, ChunkRecord>>(
                new InMemoryVectorStore().GetCollection<string, ChunkRecord>("chunks"));
        });
    }
}