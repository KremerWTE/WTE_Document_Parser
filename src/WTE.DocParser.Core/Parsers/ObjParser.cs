using WTE.DocParser.Core.Interfaces;
using WTE.DocParser.Core.Pipeline;

namespace WTE.DocParser.Core.Parsers;

/// <summary>
/// Parses Wavefront OBJ files.
/// Extracts: object/group names, vertex count, face count, material library references, comments.
/// </summary>
public sealed class ObjParser : IDocumentParser
{
    public IReadOnlyList<string> SupportedMimeTypes { get; } = ["model/obj", "model/wavefront-obj", "text/plain"];

    public async Task ParseAsync(PipelineContext context, CancellationToken cancellationToken = default)
    {
        var lines = await File.ReadAllLinesAsync(context.FilePath, cancellationToken);

        // Comments (# lines) may contain metadata
        var comments = lines.Where(l => l.TrimStart().StartsWith('#')).Take(50).ToList();
        context.RawText = string.Join("\n", comments) + "\n" + string.Join("\n", lines.Take(30));

        int vertexCount = 0, faceCount = 0, normalCount = 0, uvCount = 0;
        var objectNames  = new List<string>();
        var groupNames   = new List<string>();
        var materialLibs = new List<string>();

        foreach (var line in lines)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var trimmed = line.TrimStart();
            if (trimmed.StartsWith("v ",  StringComparison.Ordinal)) vertexCount++;
            else if (trimmed.StartsWith("vn ", StringComparison.Ordinal)) normalCount++;
            else if (trimmed.StartsWith("vt ", StringComparison.Ordinal)) uvCount++;
            else if (trimmed.StartsWith("f ",  StringComparison.Ordinal)) faceCount++;
            else if (trimmed.StartsWith("o ",  StringComparison.Ordinal))
                objectNames.Add(trimmed[2..].Trim());
            else if (trimmed.StartsWith("g ",  StringComparison.Ordinal))
                groupNames.Add(trimmed[2..].Trim());
            else if (trimmed.StartsWith("mtllib ", StringComparison.Ordinal))
                materialLibs.Add(trimmed[7..].Trim());
        }

        SetProp(context, "vertexCount",  vertexCount.ToString());
        SetProp(context, "faceCount",    faceCount.ToString());
        SetProp(context, "normalCount",  normalCount.ToString());
        SetProp(context, "uvCount",      uvCount.ToString());

        if (objectNames.Any())
            SetProp(context, "objectNames", string.Join(", ", objectNames.Distinct().Take(10)));
        if (materialLibs.Any())
            SetProp(context, "materialLibs", string.Join(", ", materialLibs));

        // First comment often has author/tool info
        if (comments.Any())
        {
            context.Structure.DocumentProperties["comments"] = string.Join(" | ", comments.Select(c => c.TrimStart('#', ' ')).Take(5));
        }
    }

    private static void SetProp(PipelineContext ctx, string key, string value)
    {
        ctx.Structure.DocumentProperties[key] = value;
        ctx.ExtractedFields[key] = value;
    }
}
