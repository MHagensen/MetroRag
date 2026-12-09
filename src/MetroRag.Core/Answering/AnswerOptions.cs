namespace MetroRag.Core.Answering;

public sealed class AnswerOptions
{
    public int Top { get; set; } = 5;
    public double MinScore { get; set; } = 0.5;
}
