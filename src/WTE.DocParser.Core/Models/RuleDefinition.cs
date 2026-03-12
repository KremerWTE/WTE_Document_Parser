namespace WTE.DocParser.Core.Models;

public class RuleDefinition
{
    public string RuleId { get; set; } = string.Empty;
    public string TargetField { get; set; } = string.Empty;
    public string? DocumentType { get; set; }
    public int Priority { get; set; } = 50;
    public bool Enabled { get; set; } = true;

    public RulePreconditions? Preconditions { get; set; }
    public ExtractionConfig Extraction { get; set; } = new();
    public ValidationConfig? Validators { get; set; }
    public int ScoreContribution { get; set; }
}

public class RulePreconditions
{
    public string? TextContains { get; set; }
    public string? TextMatchesRegex { get; set; }
    public string? DocumentType { get; set; }
}

public class ExtractionConfig
{
    public ExtractionMethod Method { get; set; }
    public string? Pattern { get; set; }
    public int? GroupIndex { get; set; } = 1;
    public string? XPath { get; set; }
    public string? JsonPath { get; set; }
    public string? LabelText { get; set; }
    public string? PropertyName { get; set; }
}

public class ValidationConfig
{
    public string? Regex { get; set; }
    public int? MinLength { get; set; }
    public int? MaxLength { get; set; }
}

public enum ExtractionMethod
{
    Regex,
    Exact,
    Positional,
    LabelValue,
    Table,
    Filename,
    Path,
    DocProperty,
    XPath,
    JsonPath
}
