namespace MetroRag.Core.Answering;

public sealed record Citation(int Number, string DocumentId, int ChunkIndex, string Excerpt);

public sealed record AskResult(bool Answered, string Answer, IReadOnlyList<Citation> Citations);