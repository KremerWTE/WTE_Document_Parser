using System.Xml;
using WTE.DocParser.Core.Interfaces;
using WTE.DocParser.Core.Pipeline;

namespace WTE.DocParser.Core.Parsers;

public sealed class XmlParser : IDocumentParser
{
    public IReadOnlyList<string> SupportedMimeTypes { get; } = ["application/xml", "text/xml"];

    public async Task ParseAsync(PipelineContext context, CancellationToken cancellationToken = default)
    {
        var xml = await File.ReadAllTextAsync(context.FilePath, cancellationToken);
        var xmlDoc = new XmlDocument();
        xmlDoc.LoadXml(xml);

        // Raw text is the full XML for regex-based rules
        context.RawText = xml;

        // Store inner text for readability in label-value extraction
        context.Structure.DocumentProperties["innerText"] = xmlDoc.DocumentElement?.InnerText ?? string.Empty;
    }
}
