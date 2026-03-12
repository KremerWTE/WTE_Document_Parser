using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using WTE.DocParser.Core.Extensions;
using WTE.DocParser.Core.Pipeline;
using WTE.DocParser.Core.Services;

Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(Host.CreateApplicationBuilder().Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
    .WriteTo.File("logs/parser-.log", rollingInterval: RollingInterval.Day)
    .CreateLogger();

var host = Host.CreateApplicationBuilder(args);
host.Logging.ClearProviders().AddSerilog();
host.Services.AddDocumentParser(host.Configuration);

var app = host.Build();

var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };

var logger = app.Services.GetRequiredService<ILogger<Program>>();
logger.LogInformation("WTE Document Parser starting");

var pipeline = app.Services.GetRequiredService<DocumentPipeline>();
var ingestion = app.Services.GetRequiredService<FileIngestionService>();

// Run ingestion and pipeline workers concurrently
await Task.WhenAll(
    ingestion.IngestAsync(pipeline, cts.Token),
    pipeline.RunAsync(cts.Token));

logger.LogInformation("WTE Document Parser complete");
