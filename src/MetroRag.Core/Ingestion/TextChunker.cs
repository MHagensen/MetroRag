using System.Text;

namespace MetroRag.Core.Ingestion;

public sealed class TextChunker(int maxChars = 1200, int overlapChars = 200)
{
    public IReadOnlyList<DocumentChunk> Chunk(string documentId, string text)
    {
        var chunks = new List<DocumentChunk>();
        var current = new StringBuilder();

        foreach (var piece in SplitIntoPieces(text))
        {
            // Er der ikke plads til næste stykke, afsluttes den aktuelle chunk,
            // og den næste starter med overlappet.
            if (current.Length > 0 && current.Length + 2 + piece.Length > maxChars)
            {
                var finished = current.ToString();
                chunks.Add(new DocumentChunk(documentId, chunks.Count, finished));
                current.Clear().Append(Overlap(finished));
            }

            if (current.Length > 0) current.Append("\n\n");
            current.Append(piece);
        }

        if (current.Length > 0)
            chunks.Add(new DocumentChunk(documentId, chunks.Count, current.ToString()));

        return chunks;
    }

    // Deler ved tomme linjer. Afsnit, der er for lange til en chunk, skæres i stykker.
    private IEnumerable<string> SplitIntoPieces(string text)
    {
        var pieceMax = maxChars - overlapChars - 2;

        var paragraphs = text
            .ReplaceLineEndings("\n")
            .Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        foreach (var paragraph in paragraphs)
        {
            for (var start = 0; start < paragraph.Length; start += pieceMax)
                yield return paragraph.Substring(start, Math.Min(pieceMax, paragraph.Length - start));
        }
    }

    // De sidste overlapChars tegn, fra første ordskel, så vi ikke starter midt i et ord.
    private string Overlap(string chunk)
    {
        var tail = chunk[^overlapChars..];
        var firstSpace = tail.IndexOf(' ');
        return firstSpace >= 0 ? tail[(firstSpace + 1)..] : tail;
    }
}