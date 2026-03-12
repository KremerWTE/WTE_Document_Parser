using System.IO.Compression;
using Microsoft.Extensions.Options;
using WTE.DocParser.Core.Configuration;
using WTE.DocParser.Core.Models;

namespace WTE.DocParser.Web.Services;

/// <summary>
/// Expands a ZIP archive and processes each supported entry through the document pipeline.
/// Includes zip-bomb guards (max entry count, max uncompressed bytes).
/// </summary>
public sealed class ZipExpansionService
{
    private readonly DocumentProcessorService _processor;
    private readonly ParserOptions _options;
    private readonly ILogger<ZipExpansionService> _logger;

    public ZipExpansionService(
        DocumentProcessorService processor,
        IOptions<ParserOptions> options,
        ILogger<ZipExpansionService> logger)
    {
        _processor = processor;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<IReadOnlyList<ZipEntryResult>> ProcessZipAsync(
        string zipPath,
        CancellationToken ct = default)
    {
        var supported = _options.SupportedExtensions
            .Select(e => "." + e.TrimStart('.').ToLowerInvariant())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var results = new List<ZipEntryResult>();
        var tempDir = Path.Combine(Path.GetTempPath(), "wte_zip_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        try
        {
            using var archive = ZipFile.OpenRead(zipPath);

            // Zip-bomb guard: entry count
            if (archive.Entries.Count > _options.MaxZipEntries)
            {
                throw new InvalidOperationException(
                    $"ZIP contains {archive.Entries.Count} entries — exceeds limit of {_options.MaxZipEntries}.");
            }

            // Zip-bomb guard: total uncompressed size
            var totalUncompressed = archive.Entries.Sum(e => e.Length);
            var limitBytes = _options.MaxZipUncompressedMb * 1024 * 1024;
            if (totalUncompressed > limitBytes)
            {
                throw new InvalidOperationException(
                    $"ZIP uncompressed size ({totalUncompressed / 1024 / 1024} MB) exceeds limit of {_options.MaxZipUncompressedMb} MB.");
            }

            var processable = archive.Entries
                .Where(e => !e.FullName.EndsWith('/') && // skip directory entries
                            supported.Contains(Path.GetExtension(e.Name)))
                .ToList();

            var skipped = archive.Entries.Count - processable.Count;
            if (skipped > 0)
                _logger.LogInformation("ZIP: skipping {N} unsupported entries", skipped);

            foreach (var entry in processable)
            {
                ct.ThrowIfCancellationRequested();

                // Extract entry to temp file preserving the original filename
                var safeFileName = Path.GetFileName(entry.FullName); // strip any path traversal
                var entryPath = Path.Combine(tempDir, safeFileName);

                // Handle duplicate names within the archive
                if (File.Exists(entryPath))
                    entryPath = Path.Combine(tempDir, $"{Path.GetFileNameWithoutExtension(safeFileName)}_{Guid.NewGuid():N}{Path.GetExtension(safeFileName)}");

                entry.ExtractToFile(entryPath);

                try
                {
                    var result = await _processor.ProcessAsync(entryPath, ct);
                    results.Add(new ZipEntryResult(entry.FullName, result, Error: null));
                    _logger.LogDebug("ZIP entry processed: {Entry}", entry.FullName);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "ZIP entry failed: {Entry}", entry.FullName);
                    results.Add(new ZipEntryResult(entry.FullName, Result: null, Error: ex.Message));
                }
            }
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }

        return results;
    }
}

public record ZipEntryResult(string EntryPath, ParseResult? Result, string? Error);
