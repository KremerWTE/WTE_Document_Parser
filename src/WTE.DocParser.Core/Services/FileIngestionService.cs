using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WTE.DocParser.Core.Configuration;
using WTE.DocParser.Core.Pipeline;

namespace WTE.DocParser.Core.Services;

/// <summary>
/// Scans the input directory and enqueues files into the pipeline channel.
/// </summary>
public sealed class FileIngestionService
{
    private readonly ParserOptions _options;
    private readonly ILogger<FileIngestionService> _logger;

    public FileIngestionService(IOptions<ParserOptions> options, ILogger<FileIngestionService> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task IngestAsync(DocumentPipeline pipeline, CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(_options.InputDirectory))
        {
            _logger.LogError("Input directory does not exist: {Dir}", _options.InputDirectory);
            pipeline.Complete();
            return;
        }

        var extensions = _options.SupportedExtensions
            .Select(e => "." + e.TrimStart('.').ToLowerInvariant())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var files = Directory
            .EnumerateFiles(_options.InputDirectory, "*.*", SearchOption.AllDirectories)
            .Where(f => extensions.Contains(Path.GetExtension(f)))
            .ToList();

        _logger.LogInformation("Found {Count} files to process in {Dir}", files.Count, _options.InputDirectory);

        foreach (var file in files)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var info = new FileInfo(file);
            if (info.Length > _options.MaxFileSizeBytes)
            {
                _logger.LogWarning("Skipping {File} — exceeds size limit ({Size} bytes)", file, info.Length);
                continue;
            }

            await pipeline.EnqueueAsync(file, cancellationToken);
        }

        pipeline.Complete();
        _logger.LogInformation("Ingestion complete — {Count} files enqueued", files.Count);
    }
}
