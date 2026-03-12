using System.Text.RegularExpressions;
using WTE.DocParser.Core.Interfaces;
using WTE.DocParser.Core.Pipeline;

namespace WTE.DocParser.Core.Parsers;

/// <summary>
/// Parses STEP files (ISO 10303-21): AP203, AP214, AP242.
/// Extracts FILE_NAME, FILE_DESCRIPTION, FILE_SCHEMA from HEADER section.
/// </summary>
public sealed class StepParser : IDocumentParser
{
    public IReadOnlyList<string> SupportedMimeTypes { get; } =
        ["model/step", "application/step", "application/x-step", "model/x.step"];

    // Matches FILE_NAME('name','timestamp',('author'),('org'),sys_id,'','');
    private static readonly Regex FileNameRx = new(
        @"FILE_NAME\s*\(\s*'(?<name>[^']*)'\s*,\s*'(?<ts>[^']*)'\s*,\s*\((?<authors>[^)]*)\)\s*,\s*\((?<orgs>[^)]*)\)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex FileDescRx = new(
        @"FILE_DESCRIPTION\s*\(\s*\((?<desc>[^)]*)\)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex FileSchemaRx = new(
        @"FILE_SCHEMA\s*\(\s*\(\s*'(?<schema>[^']+)'",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public async Task ParseAsync(PipelineContext context, CancellationToken cancellationToken = default)
    {
        // Only read HEADER section (first 4KB is always enough)
        var header = await ReadHeaderSectionAsync(context.FilePath, cancellationToken);
        context.RawText = header;

        // FILE_NAME
        var fnMatch = FileNameRx.Match(header);
        if (fnMatch.Success)
        {
            var name = fnMatch.Groups["name"].Value.Trim();
            var ts   = fnMatch.Groups["ts"].Value.Trim();
            var authors = StripQuotes(fnMatch.Groups["authors"].Value);
            var orgs    = StripQuotes(fnMatch.Groups["orgs"].Value);

            if (!string.IsNullOrWhiteSpace(name))
            {
                context.Structure.DocumentProperties["title"] = name;
                context.ExtractedFields["title"] = name;
            }
            if (!string.IsNullOrWhiteSpace(ts))
            {
                context.Structure.DocumentProperties["createdDate"] = ts;
                context.ExtractedFields["createdDate"] = ts;
            }
            if (!string.IsNullOrWhiteSpace(authors))
            {
                context.Structure.DocumentProperties["author"] = authors;
                context.ExtractedFields["author"] = authors;
            }
            if (!string.IsNullOrWhiteSpace(orgs))
                context.Structure.DocumentProperties["organization"] = orgs;
        }

        // FILE_DESCRIPTION
        var fdMatch = FileDescRx.Match(header);
        if (fdMatch.Success)
        {
            var desc = StripQuotes(fdMatch.Groups["desc"].Value).Trim();
            if (!string.IsNullOrWhiteSpace(desc))
                context.Structure.DocumentProperties["description"] = desc;
        }

        // FILE_SCHEMA (AP203, AP214, etc.)
        var fsMatch = FileSchemaRx.Match(header);
        if (fsMatch.Success)
        {
            var schema = fsMatch.Groups["schema"].Value.Trim();
            context.Structure.DocumentProperties["stepSchema"] = schema;
            context.ExtractedFields["stepSchema"] = schema;
        }
    }

    private static async Task<string> ReadHeaderSectionAsync(string path, CancellationToken ct)
    {
        var sb = new System.Text.StringBuilder();
        using var reader = new StreamReader(path);
        int charsRead = 0;
        const int maxChars = 8192;

        while (!reader.EndOfStream && charsRead < maxChars)
        {
            ct.ThrowIfCancellationRequested();
            var line = await reader.ReadLineAsync(ct);
            if (line is null) break;
            sb.AppendLine(line);
            charsRead += line.Length;
            if (line.TrimStart().StartsWith("DATA", StringComparison.OrdinalIgnoreCase)) break;
        }
        return sb.ToString();
    }

    private static string StripQuotes(string s)
        => s.Replace("'", "").Replace("\"", "").Trim(' ', ',');
}
