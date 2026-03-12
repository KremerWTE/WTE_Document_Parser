using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using WTE.DocParser.Core.Configuration;
using WTE.DocParser.Core.Interfaces;
using WTE.DocParser.Core.Models;
using WTE.DocParser.Core.Pipeline;

namespace WTE.DocParser.Web.Services;

/// <summary>
/// Processes a single document synchronously for the web API — reuses all Core pipeline logic
/// without the channel-based batch infrastructure.
/// </summary>
public sealed class DocumentProcessorService
{
    private readonly IFileTypeDetector _fileTypeDetector;
    private readonly IEnumerable<IDocumentParser> _parsers;
    private readonly IDocumentClassifier _classifier;
    private readonly IRuleEngine _ruleEngine;
    private readonly IValidator _validator;
    private readonly ParserOptions _options;
    private readonly ILogger<DocumentProcessorService> _logger;

    public DocumentProcessorService(
        IFileTypeDetector fileTypeDetector,
        IEnumerable<IDocumentParser> parsers,
        IDocumentClassifier classifier,
        IRuleEngine ruleEngine,
        IValidator validator,
        IOptions<ParserOptions> options,
        ILogger<DocumentProcessorService> logger)
    {
        _fileTypeDetector = fileTypeDetector;
        _parsers = parsers;
        _classifier = classifier;
        _ruleEngine = ruleEngine;
        _validator = validator;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<ParseResult> ProcessAsync(string filePath, CancellationToken cancellationToken = default)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var context = new PipelineContext { FilePath = filePath };

        context.DetectedMimeType = _fileTypeDetector.Detect(filePath);

        var parser = _parsers.FirstOrDefault(p =>
            p.SupportedMimeTypes.Contains(context.DetectedMimeType, StringComparer.OrdinalIgnoreCase));

        if (parser is null)
        {
            _logger.LogWarning("No parser for MIME {Mime}", context.DetectedMimeType);
            context.Diagnostics.RecordWarning($"No parser available for type: {context.DetectedMimeType}");
        }
        else
        {
            await parser.ParseAsync(context, cancellationToken);
        }

        _classifier.Classify(context);
        await _ruleEngine.RunAsync(context, cancellationToken);
        await _validator.ValidateAsync(context, cancellationToken);

        sw.Stop();
        return BuildResult(context, sw.Elapsed);
    }

    private static ParseResult BuildResult(PipelineContext ctx, TimeSpan elapsed)
    {
        var fileInfo = new FileInfo(ctx.FilePath);
        string checksum = string.Empty;
        if (fileInfo.Exists)
        {
            using var stream = File.OpenRead(ctx.FilePath);
            checksum = Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
        }

        var metadata = new DocumentMetadata
        {
            SourceFileName     = ctx.FileName,
            FileExtension      = ctx.FileExtension,
            DetectedMimeType   = ctx.DetectedMimeType,
            Checksum           = checksum,
            FileSize           = fileInfo.Exists ? fileInfo.Length : 0,
            PageCount          = ctx.Structure.PageCount > 0 ? ctx.Structure.PageCount : null,
            DocumentType       = ctx.DocumentType,
            ExtractionSource   = ctx.DetectedMimeType,
            MatchedRules       = ctx.Diagnostics.MatchedRules,
            ParserVersion      = "1.0.0",
            ValidationWarnings = ctx.Diagnostics.ValidationWarnings,
            CustomerName       = ctx.ExtractedFields.GetValueOrDefault("customerName"),
            AccountNumber      = ctx.ExtractedFields.GetValueOrDefault("accountNumber"),
            InvoiceNumber      = ctx.ExtractedFields.GetValueOrDefault("invoiceNumber"),
            PolicyNumber       = ctx.ExtractedFields.GetValueOrDefault("policyNumber"),
            ContractId         = ctx.ExtractedFields.GetValueOrDefault("contractId"),
        };

        var diagnostics = new DiagnosticsReport
        {
            RulesEvaluated     = ctx.Diagnostics.RulesEvaluated,
            RulesMatched       = ctx.Diagnostics.RulesMatched,
            RulesRejected      = ctx.Diagnostics.RulesRejected,
            ExtractedValues    = new Dictionary<string, string>(ctx.ExtractedFields),
            ValidationFailures = ctx.Diagnostics.ValidationWarnings,
            FinalStatus        = ctx.Diagnostics.ValidationWarnings.Count == 0
                                     ? ParseStatus.Success
                                     : ParseStatus.PartialSuccess,
            ProcessingDuration = elapsed
        };

        return new ParseResult
        {
            SourceFilePath = ctx.FilePath,
            Metadata       = metadata,
            Diagnostics    = diagnostics
        };
    }
}
