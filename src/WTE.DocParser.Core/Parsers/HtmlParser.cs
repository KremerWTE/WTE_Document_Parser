using HtmlAgilityPack;
using WTE.DocParser.Core.Interfaces;
using WTE.DocParser.Core.Pipeline;

namespace WTE.DocParser.Core.Parsers;

public sealed class HtmlParser : IDocumentParser
{
    public IReadOnlyList<string> SupportedMimeTypes { get; } = ["text/html"];

    public async Task ParseAsync(PipelineContext context, CancellationToken cancellationToken = default)
    {
        var html = await File.ReadAllTextAsync(context.FilePath, cancellationToken);
        var doc = new HtmlDocument();
        doc.LoadHtml(html);

        // Strip script/style nodes before extracting text
        foreach (var node in doc.DocumentNode.SelectNodes("//script|//style") ?? Enumerable.Empty<HtmlNode>())
            node.Remove();

        context.RawText = doc.DocumentNode.InnerText;

        // Extract title from <title> tag
        var titleNode = doc.DocumentNode.SelectSingleNode("//title");
        if (titleNode is not null)
            context.Structure.DocumentProperties["title"] = HtmlEntity.DeEntitize(titleNode.InnerText.Trim());
    }
}
