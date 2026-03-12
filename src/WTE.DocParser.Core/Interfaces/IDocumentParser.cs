using WTE.DocParser.Core.Pipeline;

namespace WTE.DocParser.Core.Interfaces;

public interface IDocumentParser
{
    IReadOnlyList<string> SupportedMimeTypes { get; }
    Task ParseAsync(PipelineContext context, CancellationToken cancellationToken = default);
}
