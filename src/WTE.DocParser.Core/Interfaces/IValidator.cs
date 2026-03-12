using WTE.DocParser.Core.Pipeline;

namespace WTE.DocParser.Core.Interfaces;

public interface IValidator
{
    Task ValidateAsync(PipelineContext context, CancellationToken cancellationToken = default);
}
