using System.Text.RegularExpressions;
using WTE.DocParser.Core.Interfaces;
using WTE.DocParser.Core.Pipeline;

namespace WTE.DocParser.Core.Parsers;

/// <summary>
/// Parses G-code files from common slicers (Cura, PrusaSlicer, Simplify3D, Bambu, generic CNC).
/// Extracts slicer name, print time, filament usage, temperatures, layer height from comments.
/// </summary>
public sealed class GCodeParser : IDocumentParser
{
    public IReadOnlyList<string> SupportedMimeTypes { get; } =
        ["text/x-gcode", "application/x-gcode", "text/plain"];

    // Slicer signatures: checked against first 50 comment lines
    private static readonly (string Pattern, string SlicerName)[] SlicerSignatures =
    [
        (@"Cura_SteamEngine|Ultimaker Cura",       "Ultimaker Cura"),
        (@"PrusaSlicer|Slic3rPE",                  "PrusaSlicer"),
        (@"Slic3r\b",                               "Slic3r"),
        (@"Simplify3D",                             "Simplify3D"),
        (@"IdeaMaker",                              "IdeaMaker"),
        (@"Bambu Studio|BambuStudio",               "Bambu Studio"),
        (@"KISSlicer",                              "KISSlicer"),
        (@"SuperSlicer",                            "SuperSlicer"),
        (@"OrcaSlicer",                             "OrcaSlicer"),
        (@"Mach3|LinuxCNC|Fanuc|HAAS",             "CNC Controller"),
    ];

    // Key metadata patterns: (regex, field name)
    private static readonly (Regex Rx, string Field)[] MetaPatterns =
    [
        (new(@"(?:print[ _]?time|build[ _]?time|estimated printing time[^=\n]*)[=:\s]+([0-9dhms ]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled), "printTime"),
        (new(@"(?:filament[ _]?used|total filament)[^=\n]*[=:\s]+([0-9.,]+\s*(?:mm|m|g|ml)?)", RegexOptions.IgnoreCase | RegexOptions.Compiled), "filamentUsed"),
        (new(@"(?:layer[ _]?height)[^=\n]*[=:\s]+([0-9.]+\s*mm?)", RegexOptions.IgnoreCase | RegexOptions.Compiled), "layerHeight"),
        (new(@"(?:nozzle|extruder)[ _]?(?:size|diameter)[^=\n]*[=:\s]+([0-9.]+\s*mm?)", RegexOptions.IgnoreCase | RegexOptions.Compiled), "nozzleDiameter"),
        (new(@"M104\s+S(\d+)",  RegexOptions.IgnoreCase | RegexOptions.Compiled), "extruderTempC"),
        (new(@"M140\s+S(\d+)",  RegexOptions.IgnoreCase | RegexOptions.Compiled), "bedTempC"),
        (new(@"M190\s+S(\d+)",  RegexOptions.IgnoreCase | RegexOptions.Compiled), "bedTempC"),
        (new(@"M109\s+S(\d+)",  RegexOptions.IgnoreCase | RegexOptions.Compiled), "extruderTempC"),
        (new(@"(?:total layers|layer count)[^=\n]*[=:\s]+(\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled), "totalLayers"),
        (new(@"(?:material|filament)[ _]?type[^=\n]*[=:\s]+([A-Za-z+]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled), "material"),
    ];

    public async Task ParseAsync(PipelineContext context, CancellationToken cancellationToken = default)
    {
        var lines = await File.ReadAllLinesAsync(context.FilePath, cancellationToken);

        // Build raw text from comments only (first 300 lines, skip pure move commands)
        var comments = lines
            .Take(300)
            .Where(l => l.TrimStart().StartsWith(';') || l.TrimStart().StartsWith('('))
            .ToList();

        context.RawText = string.Join("\n", comments) + "\n" + string.Join("\n", lines.Take(50));

        // Detect slicer
        var commentBlock = string.Join(" ", comments.Take(50));
        foreach (var (pattern, name) in SlicerSignatures)
        {
            if (Regex.IsMatch(commentBlock, pattern, RegexOptions.IgnoreCase))
            {
                context.Structure.DocumentProperties["slicerName"] = name;
                context.ExtractedFields["slicerName"] = name;
                break;
            }
        }

        // Extract metadata from comment block + full header
        var searchText = string.Join("\n", lines.Take(200));
        foreach (var (rx, field) in MetaPatterns)
        {
            if (context.ExtractedFields.ContainsKey(field)) continue;
            var m = rx.Match(searchText);
            if (!m.Success) continue;
            var val = m.Groups[1].Value.Trim();
            if (string.IsNullOrWhiteSpace(val)) continue;
            context.ExtractedFields[field] = val;
            context.Structure.DocumentProperties[field] = val;
        }

        // Count approximate line count (G0/G1 moves = layers of motion)
        var moveCount = lines.Count(l =>
        {
            var t = l.TrimStart();
            return t.StartsWith("G0 ", StringComparison.OrdinalIgnoreCase)
                || t.StartsWith("G1 ", StringComparison.OrdinalIgnoreCase);
        });
        context.Structure.DocumentProperties["moveCount"] = moveCount.ToString();
    }
}
