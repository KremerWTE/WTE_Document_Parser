using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WTE.DocParser.Core.Configuration;
using WTE.DocParser.Core.Interfaces;
using WTE.DocParser.Core.Models;

namespace WTE.DocParser.Core.Logging;

/// <summary>
/// Appends one JSON line per document to the audit log (JSONL format).
/// Thread-safe via SemaphoreSlim.
/// </summary>
public sealed class AuditLogger : IAuditLogger
{
    private readonly ParserOptions _options;
    private readonly ILogger<AuditLogger> _logger;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    public AuditLogger(IOptions<ParserOptions> options, ILogger<AuditLogger> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task LogAsync(ParseResult result, CancellationToken cancellationToken = default)
    {
        var logDir = Path.GetDirectoryName(_options.AuditLogPath);
        if (logDir is not null) Directory.CreateDirectory(logDir);

        var line = JsonSerializer.Serialize(new
        {
            result.ProcessedAt,
            result.SourceFilePath,
            Status = result.Diagnostics.FinalStatus.ToString(),
            result.Diagnostics.RulesMatched,
            result.Diagnostics.RulesEvaluated,
            Warnings = result.Diagnostics.ValidationFailures,
            DurationMs = result.Diagnostics.ProcessingDuration.TotalMilliseconds
        }, SerializerOptions);

        await _lock.WaitAsync(cancellationToken);
        try
        {
            await File.AppendAllTextAsync(_options.AuditLogPath, line + Environment.NewLine, cancellationToken);
        }
        finally
        {
            _lock.Release();
        }
    }
}
