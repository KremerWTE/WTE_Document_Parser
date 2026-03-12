using WTE.DocParser.Core.Models;

namespace WTE.DocParser.Core.Interfaces;

public interface IOutputFormatter
{
    Task WriteAsync(ParseResult result, CancellationToken cancellationToken = default);
}
