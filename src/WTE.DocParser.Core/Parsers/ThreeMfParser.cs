using System.IO.Compression;
using System.Xml;
using WTE.DocParser.Core.Interfaces;
using WTE.DocParser.Core.Pipeline;

namespace WTE.DocParser.Core.Parsers;

/// <summary>
/// Parses 3MF (3D Manufacturing Format) files.
/// 3MF is a ZIP archive containing XML; we read _rels/.rels and 3D/3dmodel.model.
/// Extracts: model metadata, unit, object names, triangle counts.
/// </summary>
public sealed class ThreeMfParser : IDocumentParser
{
    public IReadOnlyList<string> SupportedMimeTypes { get; } = ["model/3mf", "application/vnd.ms-package.3dmanufacturing-3dmodel+xml"];

    public Task ParseAsync(PipelineContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            using var archive = ZipFile.OpenRead(context.FilePath);

            // Find the 3D model entry
            var modelEntry = archive.Entries.FirstOrDefault(e =>
                e.FullName.EndsWith("3dmodel.model", StringComparison.OrdinalIgnoreCase)
                || e.FullName.EndsWith(".model", StringComparison.OrdinalIgnoreCase));

            if (modelEntry is null)
            {
                context.Diagnostics.RecordWarning("No 3dmodel.model found in 3MF archive");
                return Task.CompletedTask;
            }

            using var stream = modelEntry.Open();
            var xml = new XmlDocument();
            xml.Load(stream);

            var ns = new XmlNamespaceManager(xml.NameTable);
            ns.AddNamespace("m", "http://schemas.microsoft.com/3dmanufacturing/core/2015/02");

            // Model attributes: unit
            var modelNode = xml.SelectSingleNode("//m:model", ns) ?? xml.DocumentElement;
            if (modelNode?.Attributes?["unit"] is { } unitAttr)
            {
                context.Structure.DocumentProperties["unit"] = unitAttr.Value;
                context.ExtractedFields["unit"] = unitAttr.Value;
            }

            // Metadata elements
            var metaNodes = xml.SelectNodes("//m:model/m:metadata", ns) ?? xml.SelectNodes("//metadata");
            if (metaNodes is not null)
            {
                foreach (XmlNode meta in metaNodes)
                {
                    var name  = meta.Attributes?["name"]?.Value?.ToLowerInvariant();
                    var value = meta.InnerText.Trim();
                    if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(value)) continue;
                    context.Structure.DocumentProperties[name] = value;
                    if (name is "title" or "author" or "description" or "creationdate" or "modificationdate")
                        context.ExtractedFields[name] = value;
                }
            }

            // Count objects and triangles
            var objects = xml.SelectNodes("//m:object", ns) ?? xml.SelectNodes("//object");
            int objectCount = objects?.Count ?? 0;
            int triangleCount = 0;
            if (objects is not null)
                foreach (XmlNode obj in objects)
                    triangleCount += obj.SelectNodes(".//m:triangle", ns)?.Count
                                  ?? obj.SelectNodes(".//triangle")?.Count ?? 0;

            context.Structure.DocumentProperties["objectCount"]   = objectCount.ToString();
            context.Structure.DocumentProperties["triangleCount"] = triangleCount.ToString();
            context.ExtractedFields["triangleCount"]              = triangleCount.ToString();

            // Build searchable raw text from metadata values
            context.RawText = string.Join("\n", context.Structure.DocumentProperties
                .Select(kv => $"{kv.Key}: {kv.Value}"));
        }
        catch (Exception ex)
        {
            context.Diagnostics.RecordWarning($"3MF parse error: {ex.Message}");
        }

        return Task.CompletedTask;
    }
}
