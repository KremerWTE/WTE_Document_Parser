namespace WTE.DocParser.Core.Models;

public record ParseResult
{
    public required DocumentMetadata Metadata { get; init; }
    public required DiagnosticsReport Diagnostics { get; init; }
    public string SourceFilePath { get; init; } = string.Empty;
    public DateTimeOffset ProcessedAt { get; init; } = DateTimeOffset.UtcNow;
}
