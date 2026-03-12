using WTE.DocParser.Core.Interfaces;
using WTE.DocParser.Core.Pipeline;

namespace WTE.DocParser.Core.Parsers;

/// <summary>TODO Phase 2: implement using DocumentFormat.OpenXml SpreadsheetDocument.</summary>
public sealed class XlsxParser : IDocumentParser
{
    public IReadOnlyList<string> SupportedMimeTypes { get; } =
        ["application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"];

    public Task ParseAsync(PipelineContext context, CancellationToken cancellationToken = default)
    {
        context.Diagnostics.RecordWarning("XLSX parser not yet implemented");
        return Task.CompletedTask;
    }
}
