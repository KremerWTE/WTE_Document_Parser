namespace WTE.DocParser.Core.Pipeline;

/// <summary>
/// Mutable context object that flows through each pipeline stage for a single document.
/// Stages read from and write to this object; it is NOT shared across documents.
/// </summary>
public class PipelineContext
{
    public string FilePath { get; init; } = string.Empty;
    public string FileName => Path.GetFileName(FilePath);
    public string FileExtension => Path.GetExtension(FilePath).TrimStart('.').ToLowerInvariant();

    // --- Stage outputs ---
    public string DetectedMimeType { get; set; } = string.Empty;
    public string RawText { get; set; } = string.Empty;
    public DocumentStructure Structure { get; set; } = new();
    public string? DocumentType { get; set; }

    // --- Extracted field bag (rule engine writes here) ---
    public Dictionary<string, string> ExtractedFields { get; } = new(StringComparer.OrdinalIgnoreCase);

    // --- Diagnostics accumulator ---
    public DiagnosticsAccumulator Diagnostics { get; } = new();

    // --- Timestamps ---
    public DateTimeOffset StartedAt { get; } = DateTimeOffset.UtcNow;
}

public class DocumentStructure
{
    public int PageCount { get; set; }
    public List<string> Pages { get; set; } = [];
    public List<TableData> Tables { get; set; } = [];
    public string? HeaderText { get; set; }
    public string? FooterText { get; set; }
    public Dictionary<string, string> DocumentProperties { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public class TableData
{
    public int PageNumber { get; set; }
    public List<List<string>> Rows { get; set; } = [];
}

public class DiagnosticsAccumulator
{
    private readonly List<string> _ruleMatches = [];
    private readonly List<string> _validationWarnings = [];
    private int _rulesEvaluated;

    public void RecordRuleEvaluated() => Interlocked.Increment(ref _rulesEvaluated);
    public void RecordRuleMatched(string ruleId) { lock (_ruleMatches) _ruleMatches.Add(ruleId); }
    public void RecordWarning(string warning) { lock (_validationWarnings) _validationWarnings.Add(warning); }

    public int RulesEvaluated => _rulesEvaluated;
    public int RulesMatched => _ruleMatches.Count;
    public int RulesRejected => _rulesEvaluated - _ruleMatches.Count;
    public IReadOnlyList<string> MatchedRules => _ruleMatches;
    public IReadOnlyList<string> ValidationWarnings => _validationWarnings;
}
