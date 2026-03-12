using WTE.DocParser.Core.Models;

namespace WTE.DocParser.Core.Interfaces;

public interface IAuditLogger
{
    Task LogAsync(ParseResult result, CancellationToken cancellationToken = default);
}
