using System.Text;
using WTE.DocParser.Core.Interfaces;
using WTE.DocParser.Core.Pipeline;

namespace WTE.DocParser.Core.Parsers;

/// <summary>
/// Parses ASCII and binary STL (stereolithography) files.
/// Extracts: solid name, triangle count, format, bounding box dimensions.
/// </summary>
public sealed class StlParser : IDocumentParser
{
    public IReadOnlyList<string> SupportedMimeTypes { get; } =
        ["model/stl", "application/vnd.ms-pki.stl", "model/x.stl-ascii", "model/x.stl-binary"];

    public async Task ParseAsync(PipelineContext context, CancellationToken cancellationToken = default)
    {
        await using var fs = new FileStream(context.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read);

        // Detect ASCII vs binary: ASCII starts with "solid " (allow leading whitespace)
        var header = new byte[256];
        var bytesRead = await fs.ReadAsync(header, cancellationToken);
        fs.Seek(0, SeekOrigin.Begin);

        var headerStr = Encoding.ASCII.GetString(header, 0, Math.Min(bytesRead, 80));
        var isAscii = headerStr.TrimStart().StartsWith("solid", StringComparison.OrdinalIgnoreCase)
                      && !IsBinaryStl(context.FilePath);

        context.Structure.DocumentProperties["stlFormat"] = isAscii ? "ASCII" : "Binary";

        if (isAscii)
            await ParseAsciiAsync(context, cancellationToken);
        else
            ParseBinary(context, header);
    }

    private static async Task ParseAsciiAsync(PipelineContext ctx, CancellationToken ct)
    {
        var lines = await File.ReadAllLinesAsync(ctx.FilePath, ct);
        ctx.RawText = string.Join("\n", lines.Take(200)); // first 200 lines for rule matching

        // Solid name: "solid NAME"
        var solidLine = lines.FirstOrDefault(l => l.TrimStart().StartsWith("solid ", StringComparison.OrdinalIgnoreCase));
        if (solidLine is not null)
        {
            var name = solidLine.Trim().Length > 6 ? solidLine.Trim()[6..].Trim() : string.Empty;
            if (!string.IsNullOrWhiteSpace(name))
                ctx.Structure.DocumentProperties["solidName"] = name;
        }

        // Count triangles
        var triangleCount = lines.Count(l => l.TrimStart().StartsWith("facet normal", StringComparison.OrdinalIgnoreCase));
        ctx.Structure.DocumentProperties["triangleCount"] = triangleCount.ToString();
        ctx.ExtractedFields["triangleCount"] = triangleCount.ToString();

        // Bounding box from vertex lines
        ComputeBoundingBox(lines, ctx);
    }

    private static void ParseBinary(PipelineContext ctx, byte[] headerBytes)
    {
        // Binary STL: 80-byte header string + 4-byte uint32 triangle count
        var headerText = Encoding.ASCII.GetString(headerBytes, 0, Math.Min(80, headerBytes.Length)).Trim('\0', ' ');
        if (!string.IsNullOrWhiteSpace(headerText))
        {
            ctx.Structure.DocumentProperties["binaryHeader"] = headerText;
            ctx.RawText = headerText;
        }

        if (headerBytes.Length >= 84)
        {
            var triangleCount = BitConverter.ToUInt32(headerBytes, 80);
            ctx.Structure.DocumentProperties["triangleCount"] = triangleCount.ToString();
            ctx.ExtractedFields["triangleCount"] = triangleCount.ToString();
        }
    }

    private static bool IsBinaryStl(string filePath)
    {
        // Binary STL files are exactly 84 + 50*N bytes. If the file has "solid" in text but
        // the size matches the binary formula, treat as binary.
        var info = new FileInfo(filePath);
        if (info.Length < 84) return false;
        var triangleCount = (info.Length - 84) / 50;
        return (84 + triangleCount * 50) == info.Length;
    }

    private static void ComputeBoundingBox(string[] lines, PipelineContext ctx)
    {
        float minX = float.MaxValue, minY = float.MaxValue, minZ = float.MaxValue;
        float maxX = float.MinValue, maxY = float.MinValue, maxZ = float.MinValue;
        bool hasVertices = false;

        foreach (var line in lines)
        {
            var trimmed = line.TrimStart();
            if (!trimmed.StartsWith("vertex ", StringComparison.OrdinalIgnoreCase)) continue;
            var parts = trimmed[7..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3) continue;
            if (!float.TryParse(parts[0], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var x)) continue;
            if (!float.TryParse(parts[1], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var y)) continue;
            if (!float.TryParse(parts[2], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var z)) continue;

            hasVertices = true;
            if (x < minX) minX = x; if (x > maxX) maxX = x;
            if (y < minY) minY = y; if (y > maxY) maxY = y;
            if (z < minZ) minZ = z; if (z > maxZ) maxZ = z;
        }

        if (!hasVertices) return;
        ctx.Structure.DocumentProperties["boundingBox"] =
            $"{maxX - minX:F3} x {maxY - minY:F3} x {maxZ - minZ:F3}";
        ctx.ExtractedFields["boundingBox"] = ctx.Structure.DocumentProperties["boundingBox"];
    }
}
