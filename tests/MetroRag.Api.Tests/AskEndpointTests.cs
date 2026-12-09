using System.Net;
using System.Net.Http.Json;
using MetroRag.Core.Answering;
using MetroRag.Core.Ingestion;
using Microsoft.Extensions.DependencyInjection;

namespace MetroRag.Api.Tests;

public class AskEndpointTests
{
    private const string CyclingRules =
        "Du må gerne tage din cykel med i Metroen – dog ikke på hverdage mellem kl. 7.00 og 9.00.";

    [Fact]
    public async Task Relevant_source_gives_answer_with_citation()
    {
        await using var factory = new RagApiFactory();
        await IndexAsync(factory, "cykler", CyclingRules);
        factory.Chat.NextResponse = """{ "answered": true, "answer": "Ikke mellem 7 og 9 på hverdage.", "sources": [1] }""";

        var result = await AskAsync(factory, "Må jeg tage cyklen med om morgenen?");

        Assert.True(result.Answered);
        var citation = Assert.Single(result.Citations);
        Assert.Equal("cykler", citation.DocumentId);

        // Modellen fik kilden med nummer og tekst.
        Assert.Contains(factory.Chat.LastMessages, m => m.Text.Contains("[1]") && m.Text.Contains("7.00"));
    }

    [Fact]
    public async Task Invented_source_numbers_are_dropped()
    {
        await using var factory = new RagApiFactory();
        await IndexAsync(factory, "cykler", CyclingRules);
        factory.Chat.NextResponse = """{ "answered": true, "answer": "Ikke mellem 7 og 9.", "sources": [1, 99] }""";

        var result = await AskAsync(factory, "Må jeg tage cyklen med om morgenen?");

        var citation = Assert.Single(result.Citations);
        Assert.Equal(1, citation.Number);
    }

    [Fact]
    public async Task Answer_without_valid_source_is_not_answered()
    {
        await using var factory = new RagApiFactory();
        await IndexAsync(factory, "cykler", CyclingRules);
        factory.Chat.NextResponse = """{ "answered": true, "answer": "Selvfølgelig, det koster 50 kr.", "sources": [99] }""";

        var result = await AskAsync(factory, "Hvad koster en cykelbillet?");

        Assert.False(result.Answered);
        Assert.Empty(result.Citations);
        Assert.DoesNotContain("50 kr", result.Answer);
    }

    [Fact]
    public async Task No_relevant_sources_means_model_is_not_called()
    {
        await using var factory = new RagApiFactory();   // intet indekseret

        var result = await AskAsync(factory, "Hvad koster en bil    let til Aarhus?");

        Assert.False(result.Answered);
        Assert.Equal(0, factory.Chat.CallCount);
    }

    [Fact]
    public async Task Empty_question_returns_400()
    {
        await using var factory = new RagApiFactory();

        var response = await factory.CreateClient().PostAsJsonAsync("/ask", new { question = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static Task IndexAsync(RagApiFactory factory, string documentId, string text) =>
        factory.Services.GetRequiredService<IngestionService>().IngestAsync(documentId, text);

    private static async Task<AskResult> AskAsync(RagApiFactory factory, string question)
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/ask", new { question });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AskResult>())!;
    }
}