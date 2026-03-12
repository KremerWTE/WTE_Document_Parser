using WTE.DocParser.Core.Interfaces;
using WTE.DocParser.Core.Pipeline;

namespace WTE.DocParser.Core.Parsers;

public sealed class JsonParser : IDocumentParser
{
    public IReadOnlyList<string> SupportedMimeTypes { get; } = ["application/json"];

    public async Task ParseAsync(PipelineContext context, CancellationToken cancellationToken = default)
    {
        // Raw text is the JSON content; rule engine can use regex or JsonPath rules against it
        context.RawText = await File.ReadAllTextAsync(context.FilePath, cancellationToken);
    }
}
