using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Microsoft.Extensions.Logging;
using WTE.DocParser.Core.Interfaces;
using WTE.DocParser.Core.Pipeline;

namespace WTE.DocParser.Core.Parsers;

public sealed class DocxParser : IDocumentParser
{
    private readonly ILogger<DocxParser> _logger;

    public DocxParser(ILogger<DocxParser> logger) => _logger = logger;

    public IReadOnlyList<string> SupportedMimeTypes { get; } =
        ["application/vnd.openxmlformats-officedocument.wordprocessingml.document"];

    public Task ParseAsync(PipelineContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            using var doc = WordprocessingDocument.Open(context.FilePath, isEditable: false);
            var main = doc.MainDocumentPart ?? throw new InvalidOperationException("No main document part");

            // Core properties
            var core = doc.PackageProperties;
            if (core.Title is not null) context.Structure.DocumentProperties["title"] = core.Title;
            if (core.Creator is not null) context.Structure.DocumentProperties["author"] = core.Creator;
            if (core.Created.HasValue) context.Structure.DocumentProperties["createdDate"] = core.Created.Value.ToString("O");
            if (core.Modified.HasValue) context.Structure.DocumentProperties["modifiedDate"] = core.Modified.Value.ToString("O");

            var sb = new System.Text.StringBuilder();

            // Paragraphs
            foreach (var para in main.Document.Body?.Descendants<Paragraph>() ?? [])
            {
                cancellationToken.ThrowIfCancellationRequested();
                var text = para.InnerText;
                if (!string.IsNullOrWhiteSpace(text))
                    sb.AppendLine(text);
            }

            // Tables
            foreach (var table in main.Document.Body?.Descendants<Table>() ?? [])
            {
                cancellationToken.ThrowIfCancellationRequested();
                var tableData = new TableData();
                foreach (var row in table.Descendants<TableRow>())
                {
                    var cells = row.Descendants<TableCell>().Select(c => c.InnerText.Trim()).ToList();
                    tableData.Rows.Add(cells);
                    sb.AppendLine(string.Join("\t", cells));
                }
                context.Structure.Tables.Add(tableData);
            }

            context.RawText = sb.ToString();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "DOCX parsing failed for {File}", context.FileName);
            context.Diagnostics.RecordWarning($"DOCX parse error: {ex.Message}");
        }

        return Task.CompletedTask;
    }
}
