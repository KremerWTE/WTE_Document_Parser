using WTE.DocParser.Core.Interfaces;
using WTE.DocParser.Core.Pipeline;

namespace WTE.DocParser.Core.Parsers;

public sealed class TxtParser : IDocumentParser
{
    public IReadOnlyList<string> SupportedMimeTypes { get; } = ["text/plain"];

    public async Task ParseAsync(PipelineContext context, CancellationToken cancellationToken = default)
    {
        context.RawText = await File.ReadAllTextAsync(context.FilePath, cancellationToken);
    }
}
