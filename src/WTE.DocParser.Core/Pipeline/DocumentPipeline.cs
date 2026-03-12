using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WTE.DocParser.Core.Configuration;
using WTE.DocParser.Core.Interfaces;
using WTE.DocParser.Core.Models;

namespace WTE.DocParser.Core.Pipeline;

/// <summary>
/// Multi-threaded document processing pipeline.
///
/// Architecture:
///   FileIngestion Channel → [N parser workers] → [rule engine] → [validation] → [output + audit]
///
/// Each stage is a bounded channel. Workers drain the channel concurrently up to DegreeOfParallelism.
/// </summary>
public sealed class DocumentPipeline : IAsyncDisposable
{
    private readonly ParserOptions _options;
    private readonly IFileTypeDetector _fileTypeDetector;
    private readonly IEnumerable<IDocumentParser> _parsers;
    private readonly IDocumentClassifier _classifier;
    private readonly IRuleEngine _ruleEngine;
    private readonly IValidator _validator;
    private readonly IOutputFormatter _outputFormatter;
    private readonly IAuditLogger _auditLogger;
    private readonly ILogger<DocumentPipeline> _logger;

    private readonly Channel<string> _inputChannel;

    public DocumentPipeline(
        IOptions<ParserOptions> options,
        IFileTypeDetector fileTypeDetector,
        IEnumerable<IDocumentParser> parsers,
        IDocumentClassifier classifier,
        IRuleEngine ruleEngine,
        IValidator validator,
        IOutputFormatter outputFormatter,
        IAuditLogger auditLogger,
        ILogger<DocumentPipeline> logger)
    {
        _options = options.Value;
        _fileTypeDetector = fileTypeDetector;
        _parsers = parsers;
        _classifier = classifier;
        _ruleEngine = ruleEngine;
        _validator = validator;
        _outputFormatter = outputFormatter;
        _auditLogger = auditLogger;
        _logger = logger;

        _inputChannel = Channel.CreateBounded<string>(new BoundedChannelOptions(_options.ChannelCapacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = false,
            SingleWriter = true
        });
    }

    /// <summary>
    /// Enqueues a file path for processing. Call from the producer (ingestion service).
    /// </summary>
    public ValueTask EnqueueAsync(string filePath, CancellationToken cancellationToken = default)
        => _inputChannel.Writer.WriteAsync(filePath, cancellationToken);

    /// <summary>
    /// Signals that no more files will be enqueued.
    /// </summary>
    public void Complete() => _inputChannel.Writer.Complete();

    /// <summary>
    /// Starts N consumer workers and waits until all files are processed.
    /// </summary>
    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        var workers = Enumerable
            .Range(0, _options.DegreeOfParallelism)
            .Select(_ => WorkerLoopAsync(cancellationToken))
            .ToArray();

        await Task.WhenAll(workers);
    }

    private async Task WorkerLoopAsync(CancellationToken cancellationToken)
    {
        await foreach (var filePath in _inputChannel.Reader.ReadAllAsync(cancellationToken))
        {
            await ProcessFileAsync(filePath, cancellationToken);
        }
    }

    private async Task ProcessFileAsync(string filePath, CancellationToken cancellationToken)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var context = new PipelineContext { FilePath = filePath };

        try
        {
            _logger.LogDebug("Processing {File}", Path.GetFileName(filePath));

            // Stage 1: File type detection
            context.DetectedMimeType = _fileTypeDetector.Detect(filePath);

            // Stage 2: Select and run the appropriate parser
            var parser = ResolveParser(context.DetectedMimeType);
            if (parser is null)
            {
                _logger.LogWarning("No parser found for MIME type {Mime} — skipping {File}",
                    context.DetectedMimeType, filePath);
                return;
            }

            await parser.ParseAsync(context, cancellationToken);

            // Stage 3: Document classification
            var confidence = _classifier.Classify(context);
            _logger.LogDebug("Classified {File} as '{Type}' (score {Score})",
                context.FileName, context.DocumentType, confidence);

            // Stage 4: Rule engine
            await _ruleEngine.RunAsync(context, cancellationToken);

            // Stage 5: Validation
            await _validator.ValidateAsync(context, cancellationToken);

            // Stage 6: Build result and emit
            sw.Stop();
            var result = BuildResult(context, sw.Elapsed);

            await Task.WhenAll(
                _outputFormatter.WriteAsync(result, cancellationToken),
                _auditLogger.LogAsync(result, cancellationToken));
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Processing cancelled for {File}", filePath);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to process {File}", filePath);
        }
    }

    private IDocumentParser? ResolveParser(string mimeType)
        => _parsers.FirstOrDefault(p => p.SupportedMimeTypes.Contains(mimeType, StringComparer.OrdinalIgnoreCase));

    private static ParseResult BuildResult(PipelineContext ctx, TimeSpan elapsed)
    {
        var fileInfo = new FileInfo(ctx.FilePath);
        var checksum = ComputeChecksum(ctx.FilePath);

        var metadata = new DocumentMetadata
        {
            SourceFileName = ctx.FileName,
            FileExtension = ctx.FileExtension,
            DetectedMimeType = ctx.DetectedMimeType,
            Checksum = checksum,
            FileSize = fileInfo.Exists ? fileInfo.Length : 0,
            PageCount = ctx.Structure.PageCount > 0 ? ctx.Structure.PageCount : null,
            DocumentType = ctx.DocumentType,
            ExtractionSource = ctx.DetectedMimeType,
            MatchedRules = ctx.Diagnostics.MatchedRules,
            ParserVersion = "1.0.0",
            ValidationWarnings = ctx.Diagnostics.ValidationWarnings,
            // Business fields from extracted bag
            CustomerName = ctx.ExtractedFields.GetValueOrDefault("customerName"),
            AccountNumber = ctx.ExtractedFields.GetValueOrDefault("accountNumber"),
            InvoiceNumber = ctx.ExtractedFields.GetValueOrDefault("invoiceNumber"),
            PolicyNumber = ctx.ExtractedFields.GetValueOrDefault("policyNumber"),
            ContractId = ctx.ExtractedFields.GetValueOrDefault("contractId"),
        };

        var diagnostics = new DiagnosticsReport
        {
            RulesEvaluated = ctx.Diagnostics.RulesEvaluated,
            RulesMatched = ctx.Diagnostics.RulesMatched,
            RulesRejected = ctx.Diagnostics.RulesRejected,
            ExtractedValues = new Dictionary<string, string>(ctx.ExtractedFields),
            ValidationFailures = ctx.Diagnostics.ValidationWarnings,
            FinalStatus = ctx.Diagnostics.ValidationWarnings.Count == 0 ? ParseStatus.Success : ParseStatus.PartialSuccess,
            ProcessingDuration = elapsed
        };

        return new ParseResult
        {
            SourceFilePath = ctx.FilePath,
            Metadata = metadata,
            Diagnostics = diagnostics
        };
    }

    private static string ComputeChecksum(string filePath)
    {
        if (!File.Exists(filePath)) return string.Empty;
        using var stream = File.OpenRead(filePath);
        var hash = System.Security.Cryptography.SHA256.HashData(stream);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
