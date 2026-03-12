using Microsoft.Extensions.Logging;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using WTE.DocParser.Core.Interfaces;
using WTE.DocParser.Core.Pipeline;

namespace WTE.DocParser.Core.Parsers;

public sealed class PdfParser : IDocumentParser
{
    private readonly ILogger<PdfParser> _logger;

    public PdfParser(ILogger<PdfParser> logger) => _logger = logger;

    public IReadOnlyList<string> SupportedMimeTypes { get; } = ["application/pdf"];

    public Task ParseAsync(PipelineContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            using var doc = PdfDocument.Open(context.FilePath);

            context.Structure.PageCount = doc.NumberOfPages;

            // Extract document-level properties
            var info = doc.Information;
            if (!string.IsNullOrWhiteSpace(info.Title))
                context.Structure.DocumentProperties["title"] = info.Title;
            if (!string.IsNullOrWhiteSpace(info.Author))
                context.Structure.DocumentProperties["author"] = info.Author;
            if (!string.IsNullOrWhiteSpace(info.CreationDate))
                context.Structure.DocumentProperties["createdDate"] = info.CreationDate;
            if (!string.IsNullOrWhiteSpace(info.ModifiedDate))
                context.Structure.DocumentProperties["modifiedDate"] = info.ModifiedDate;

            var sb = new System.Text.StringBuilder();

            foreach (var page in doc.GetPages())
            {
                cancellationToken.ThrowIfCancellationRequested();
                var pageText = ContentOrderTextExtractor.GetText(page);
                context.Structure.Pages.Add(pageText);
                sb.AppendLine(pageText);
            }

            context.RawText = sb.ToString();

            // Detect born-digital vs scanned: scanned pages have no text
            var avgCharsPerPage = context.RawText.Length / (double)Math.Max(context.Structure.PageCount, 1);
            if (avgCharsPerPage < 50)
            {
                _logger.LogWarning("{File} may be a scanned PDF (avg {Chars:F0} chars/page). OCR not implemented.",
                    context.FileName, avgCharsPerPage);
                context.Diagnostics.RecordWarning("Possible scanned PDF — text extraction may be incomplete");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "PDF parsing failed for {File}", context.FileName);
            context.Diagnostics.RecordWarning($"PDF parse error: {ex.Message}");
        }

        return Task.CompletedTask;
    }
}
