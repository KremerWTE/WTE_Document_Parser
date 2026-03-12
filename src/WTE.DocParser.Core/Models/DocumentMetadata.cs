namespace WTE.DocParser.Core.Models;

public record DocumentMetadata
{
    // --- File metadata ---
    public string SourceFileName { get; init; } = string.Empty;
    public string FileExtension { get; init; } = string.Empty;
    public string DetectedMimeType { get; init; } = string.Empty;
    public string Checksum { get; init; } = string.Empty;
    public long FileSize { get; init; }

    // --- Document properties ---
    public int? PageCount { get; init; }
    public string? Title { get; init; }
    public string? Author { get; init; }
    public DateTime? CreatedDate { get; init; }
    public DateTime? ModifiedDate { get; init; }
    public string? DocumentType { get; init; }

    // --- Business metadata ---
    public string? CustomerName { get; init; }
    public string? AccountNumber { get; init; }
    public string? InvoiceNumber { get; init; }
    public DateTime? StatementDate { get; init; }
    public string? PolicyNumber { get; init; }
    public string? ContractId { get; init; }

    // --- Content-derived metadata ---
    public string? Language { get; init; }

    // --- Diagnostics / extraction provenance ---
    public string ExtractionSource { get; init; } = string.Empty;
    public IReadOnlyList<string> MatchedRules { get; init; } = [];
    public string ParserVersion { get; init; } = string.Empty;
    public double ConfidenceScore { get; init; }
    public IReadOnlyList<string> ValidationWarnings { get; init; } = [];
}
