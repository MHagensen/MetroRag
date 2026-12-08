using System.ClientModel;
using Azure.AI.OpenAI;
using CommunityToolkit.VectorData.InMemory;
using MetroRag.Core.Ingestion;
using MetroRag.Core.Retrieval;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.VectorData;

var builder = WebApplication.CreateBuilder(args);

// ---------- Services (registrering) ----------

builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();

// Azure OpenAI-klient. Lazy: oprettes først, når nogen beder om den,
// så appen kan starte uden nøgle (fx i testene på CI).
builder.Services.AddSingleton(sp =>
{
    var cfg = sp.GetRequiredService<IConfiguration>().GetSection("AzureOpenAI");
    return new AzureOpenAIClient(new Uri(cfg["Endpoint"]!), new ApiKeyCredential(cfg["ApiKey"]!));
});

// Embedding-generator bygget oven på Azure-klienten.
builder.Services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(sp =>
{
    var deployment = sp.GetRequiredService<IConfiguration>()["AzureOpenAI:EmbeddingDeployment"]!;
    return sp.GetRequiredService<AzureOpenAIClient>()
        .GetEmbeddingClient(deployment)
        .AsIEmbeddingGenerator();
});

// Vektorstore i hukommelsen. Skiftes til Azure AI Search i blok 5.
builder.Services.AddSingleton(new InMemoryVectorStore());
builder.Services.AddSingleton<VectorStoreCollection<string, ChunkRecord>>(sp =>
    sp.GetRequiredService<InMemoryVectorStore>().GetCollection<string, ChunkRecord>("chunks"));

// Vores egne klasser fra MetroRag.Core.
builder.Services.AddSingleton(new TextChunker());
builder.Services.AddSingleton<IngestionService>();
builder.Services.AddSingleton<Retriever>();

var app = builder.Build();

// ---------- Pipeline og endpoints ----------

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.MapHealthChecks("/health");

app.MapGet("/search", (string q, Retriever retriever, CancellationToken ct) =>
    retriever.SearchAsync(q, top: 3, ct));

// ---------- Indeksering ved opstart ----------
// Slås til med Ingestion__OnStartup=true i launchSettings.json (ikke i testene).

var ingestOnStartup = app.Configuration.GetValue<bool>("Ingestion:OnStartup");
app.Logger.LogInformation("Ingestion ved opstart: {Enabled}", ingestOnStartup);

if (ingestOnStartup)
{
    var dataDir = Path.Combine(
        app.Environment.ContentRootPath,
        app.Configuration["Ingestion:DataDirectory"] ?? "data/raw");

    var files = Directory.EnumerateFiles(dataDir)
        .Where(f => f.EndsWith(".md") || f.EndsWith(".txt"))
        .ToList();

    app.Logger.LogInformation("Leder i {Dir}: fandt {Count} filer", Path.GetFullPath(dataDir), files.Count);

    var ingestion = app.Services.GetRequiredService<IngestionService>();

    foreach (var file in files)
    {
        var documentId = Path.GetFileNameWithoutExtension(file);
        var text = await File.ReadAllTextAsync(file);
        var count = await ingestion.IngestAsync(documentId, text);

        app.Logger.LogInformation("Indekserede {Document}: {Count} chunks", documentId, count);
    }
}

app.Run();

// Gør Program synlig for testprojektet (WebApplicationFactory<Program>).
public partial class Program;