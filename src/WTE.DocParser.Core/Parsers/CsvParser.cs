using WTE.DocParser.Core.Interfaces;
using WTE.DocParser.Core.Pipeline;

namespace WTE.DocParser.Core.Parsers;

public sealed class CsvParser : IDocumentParser
{
    public IReadOnlyList<string> SupportedMimeTypes { get; } = ["text/csv", "text/plain"];

    public async Task ParseAsync(PipelineContext context, CancellationToken cancellationToken = default)
    {
        var lines = await File.ReadAllLinesAsync(context.FilePath, cancellationToken);
        if (lines.Length == 0) return;

        var delimiter = DetectDelimiter(lines[0]);
        var table = new TableData();

        foreach (var line in lines)
        {
            cancellationToken.ThrowIfCancellationRequested();
            table.Rows.Add([.. line.Split(delimiter)]);
        }

        context.Structure.Tables.Add(table);
        context.RawText = string.Join(Environment.NewLine, lines);
    }

    private static char DetectDelimiter(string headerLine)
    {
        // Count candidate delimiters and pick the most frequent
        char[] candidates = [',', '\t', '|', ';'];
        return candidates.MaxBy(c => headerLine.Count(ch => ch == c));
    }
}
