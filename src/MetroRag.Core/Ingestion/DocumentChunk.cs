namespace MetroRag.Core.Ingestion;

public sealed record DocumentChunk(string DocumentId, int Index, string Text);