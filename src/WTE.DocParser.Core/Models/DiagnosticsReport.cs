namespace WTE.DocParser.Core.Models;

public record DiagnosticsReport
{
    public int RulesEvaluated { get; init; }
    public int RulesMatched { get; init; }
    public int RulesRejected { get; init; }
    public IReadOnlyDictionary<string, string> ExtractedValues { get; init; } = new Dictionary<string, string>();
    public IReadOnlyList<string> ValidationFailures { get; init; } = [];
    public ParseStatus FinalStatus { get; init; }
    public TimeSpan ProcessingDuration { get; init; }
}

public enum ParseStatus
{
    Success,
    PartialSuccess,
    Failed,
    Skipped
}
