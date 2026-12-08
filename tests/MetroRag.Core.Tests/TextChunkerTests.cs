using MetroRag.Core.Ingestion;

namespace MetroRag.Core.Tests;

public class TextChunkerTests
{
    private readonly TextChunker _chunker = new(maxChars: 300, overlapChars: 60);

    private static string Paragraph(int n) =>
        $"Afsnit {n}: " + string.Join(" ", Enumerable.Repeat("ord", 20));

    private static string ManyParagraphs(int count) =>
        string.Join("\n\n", Enumerable.Range(1, count).Select(Paragraph));

    [Fact]
    public void Empty_text_gives_no_chunks()
    {
        Assert.Empty(_chunker.Chunk("doc", "   \n\n  "));
    }

    [Fact]
    public void Short_text_gives_one_chunk()
    {
        var chunks = _chunker.Chunk("doc", "Kort tekst.");

        var chunk = Assert.Single(chunks);
        Assert.Equal("Kort tekst.", chunk.Text);
    }

    [Fact]
    public void No_chunk_exceeds_max_length()
    {
        var chunks = _chunker.Chunk("doc", ManyParagraphs(30));

        Assert.True(chunks.Count > 1);
        Assert.All(chunks, c => Assert.True(c.Text.Length <= 300, $"Chunk {c.Index} er {c.Text.Length} tegn"));
    }

    [Fact]
    public void Consecutive_chunks_overlap()
    {
        var chunks = _chunker.Chunk("doc", ManyParagraphs(30));

        for (var i = 0; i < chunks.Count - 1; i++)
        {
            var endOfPrevious = chunks[i].Text[^30..];
            Assert.Contains(endOfPrevious, chunks[i + 1].Text);
        }
    }

    [Fact]
    public void Chunks_are_numbered_and_tagged_with_document()
    {
        var chunks = _chunker.Chunk("rejseregler", ManyParagraphs(30));

        Assert.Equal(Enumerable.Range(0, chunks.Count), chunks.Select(c => c.Index));
        Assert.All(chunks, c => Assert.Equal("rejseregler", c.DocumentId));
    }

    [Fact]
    public void Very_long_paragraph_is_split()
    {
        var longParagraph = string.Join(" ", Enumerable.Repeat("ord", 300));

        var chunks = _chunker.Chunk("doc", longParagraph);

        Assert.True(chunks.Count > 1);
        Assert.All(chunks, c => Assert.True(c.Text.Length <= 300));
    }
}