using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WTE.DocParser.Core.Classification;
using WTE.DocParser.Core.Configuration;
using WTE.DocParser.Core.Detection;
using WTE.DocParser.Core.Interfaces;
using WTE.DocParser.Core.Logging;
using WTE.DocParser.Core.Models;
using WTE.DocParser.Core.Output;
using WTE.DocParser.Core.Parsers;
using WTE.DocParser.Core.Pipeline;
using WTE.DocParser.Core.Rules;
using WTE.DocParser.Core.Services;
using WTE.DocParser.Core.Validation;

namespace WTE.DocParser.Core.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddDocumentParser(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<ParserOptions>(configuration.GetSection(ParserOptions.SectionName));

        // Detection & classification
        services.AddSingleton<IFileTypeDetector, FileTypeDetector>();
        services.AddSingleton<IDocumentClassifier, DocumentClassifier>();

        // Parsers (all registered; pipeline resolves by MIME type at runtime)
        services.AddSingleton<IDocumentParser, PdfParser>();
        services.AddSingleton<IDocumentParser, DocxParser>();
        services.AddSingleton<IDocumentParser, TxtParser>();
        services.AddSingleton<IDocumentParser, CsvParser>();
        services.AddSingleton<IDocumentParser, XlsxParser>();
        services.AddSingleton<IDocumentParser, HtmlParser>();
        services.AddSingleton<IDocumentParser, XmlParser>();
        services.AddSingleton<IDocumentParser, JsonParser>();
        // CAD / Manufacturing parsers
        services.AddSingleton<IDocumentParser, StlParser>();
        services.AddSingleton<IDocumentParser, StepParser>();
        services.AddSingleton<IDocumentParser, DxfParser>();
        services.AddSingleton<IDocumentParser, GCodeParser>();
        services.AddSingleton<IDocumentParser, ThreeMfParser>();
        services.AddSingleton<IDocumentParser, ObjParser>();

        // Rules
        services.AddSingleton<YamlRuleLoader>();
        services.AddSingleton<IReadOnlyList<RuleDefinition>>(sp =>
        {
            var loader = sp.GetRequiredService<YamlRuleLoader>();
            var options = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<ParserOptions>>().Value;
            return loader.LoadFromDirectory(options.RulesDirectory);
        });
        services.AddSingleton<IRuleEngine, RuleEngine>();

        // Validation & output
        services.AddSingleton<IValidator, MetadataValidator>();
        services.AddSingleton<IOutputFormatter, JsonOutputFormatter>();
        services.AddSingleton<IAuditLogger, AuditLogger>();

        // Pipeline & ingestion
        services.AddSingleton<DocumentPipeline>();
        services.AddSingleton<FileIngestionService>();

        return services;
    }
}
