using WTE.DocParser.Core.Interfaces;
using WTE.DocParser.Core.Pipeline;

namespace WTE.DocParser.Core.Parsers;

/// <summary>
/// Parses DXF (Drawing Exchange Format) files.
/// Extracts HEADER variables: AutoCAD version, drawing units, author, dates, layer count.
/// Supports ASCII DXF only (binary DXF starts with "AutoCAD Binary DXF").
/// </summary>
public sealed class DxfParser : IDocumentParser
{
    public IReadOnlyList<string> SupportedMimeTypes { get; } =
        ["image/vnd.dxf", "application/dxf", "model/vnd.dxf"];

    public async Task ParseAsync(PipelineContext context, CancellationToken cancellationToken = default)
    {
        var lines = await File.ReadAllLinesAsync(context.FilePath, cancellationToken);

        if (lines.Length > 0 && lines[0].Contains("AutoCAD Binary DXF", StringComparison.OrdinalIgnoreCase))
        {
            context.Diagnostics.RecordWarning("Binary DXF detected — only ASCII DXF is supported");
            context.RawText = lines[0];
            return;
        }

        context.RawText = string.Join("\n", lines.Take(500));

        // DXF group-code parser: lines alternate between group code (int) and value
        var vars = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string? currentVar = null;

        for (int i = 0; i + 1 < lines.Length; i += 2)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var codeStr = lines[i].Trim();
            var value   = lines[i + 1].Trim();

            if (!int.TryParse(codeStr, out var code)) continue;

            if (code == 9 && value.StartsWith('$'))
            {
                currentVar = value;
                continue;
            }

            if (currentVar is not null && (code == 1 || code == 2 || code == 70))
            {
                vars[currentVar] = value;
                currentVar = null;
            }
        }

        Map(vars, "$ACADVER",    "acadVersion",  context);
        Map(vars, "$DWGCODEPAGE","codePage",     context);
        Map(vars, "$INSUNITS",   "drawingUnits", context);
        Map(vars, "$TDCREATE",   "createdDate",  context);
        Map(vars, "$TDUPDATE",   "modifiedDate", context);
        Map(vars, "$LASTSAVEDBY","author",       context);

        // Count LAYER definitions
        var layerCount = CountSection(lines, "LAYER");
        if (layerCount > 0)
        {
            context.Structure.DocumentProperties["layerCount"] = layerCount.ToString();
            context.ExtractedFields["layerCount"] = layerCount.ToString();
        }
    }

    private static void Map(Dictionary<string, string> vars, string dxfKey, string field, PipelineContext ctx)
    {
        if (!vars.TryGetValue(dxfKey, out var val) || string.IsNullOrWhiteSpace(val)) return;
        // Translate $INSUNITS integer codes
        if (dxfKey == "$INSUNITS")
            val = val switch { "1"=>"Inches","2"=>"Feet","4"=>"Millimeters","5"=>"Centimeters","6"=>"Meters", _ => $"Code {val}" };
        ctx.Structure.DocumentProperties[field] = val;
        ctx.ExtractedFields[field] = val;
    }

    private static int CountSection(string[] lines, string sectionName)
    {
        int count = 0;
        for (int i = 0; i + 1 < lines.Length; i++)
        {
            if (lines[i].Trim() == "0" && lines[i + 1].Trim().Equals(sectionName, StringComparison.OrdinalIgnoreCase))
                count++;
        }
        return Math.Max(0, count - 1); // subtract SECTION/ENDSEC entries
    }
}
