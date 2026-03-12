using WTE.DocParser.Core.Pipeline;

namespace WTE.DocParser.Core.Interfaces;

public interface IRuleEngine
{
    Task RunAsync(PipelineContext context, CancellationToken cancellationToken = default);
}
