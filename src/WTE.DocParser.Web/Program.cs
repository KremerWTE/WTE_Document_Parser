using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using Microsoft.Extensions.Options;
using Serilog;
using WTE.DocParser.Core.Configuration;
using WTE.DocParser.Core.Extensions;
using WTE.DocParser.Web.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((ctx, cfg) => cfg
    .ReadFrom.Configuration(ctx.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.File("logs/web-.log", rollingInterval: RollingInterval.Day));

builder.Services.AddDocumentParser(builder.Configuration);
builder.Services.AddScoped<DocumentProcessorService>();
builder.Services.AddScoped<ZipExpansionService>();

builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    o.SerializerOptions.WriteIndented = true;
});

// Raise multipart body size limit to accommodate batch uploads
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(o =>
{
    o.MultipartBodyLengthLimit = 500 * 1024 * 1024; // 500 MB total
    o.ValueCountLimit = 200;
});

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();

// ── POST /api/parse — single file or ZIP archive ───────────────────────────
app.MapPost("/api/parse", async (
    IFormFile file,
    DocumentProcessorService processor,
    ZipExpansionService zipService,
    CancellationToken ct) =>
{
    if (file.Length == 0)
        return Results.BadRequest(new { error = "Empty file" });

    var tempDir = Path.Combine(Path.GetTempPath(), "wte_parser");
    Directory.CreateDirectory(tempDir);
    var tempPath = Path.Combine(tempDir, Path.GetFileName(file.FileName));

    await using (var stream = File.Create(tempPath))
        await file.CopyToAsync(stream, ct);

    try
    {
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();

        if (ext == ".zip")
        {
            var zipResults = await zipService.ProcessZipAsync(tempPath, ct);
            return Results.Ok(new
            {
                source = file.FileName,
                type = "zip",
                entryCount = zipResults.Count,
                results = zipResults
            });
        }

        var result = await processor.ProcessAsync(tempPath, ct);
        return Results.Ok(result);
    }
    catch (InvalidOperationException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
    finally
    {
        File.Delete(tempPath);
    }
})
.DisableAntiforgery();

// ── POST /api/parse-batch — multiple files in one request ──────────────────
app.MapPost("/api/parse-batch", async (
    IFormFileCollection files,
    DocumentProcessorService processor,
    ZipExpansionService zipService,
    IOptions<ParserOptions> options,
    ILogger<Program> logger,
    CancellationToken ct) =>
{
    var opts = options.Value;

    if (files.Count == 0)
        return Results.BadRequest(new { error = "No files provided" });

    if (files.Count > opts.MaxFilesPerBatch)
        return Results.BadRequest(new { error = $"Too many files. Maximum per batch: {opts.MaxFilesPerBatch}" });

    var tempDir = Path.Combine(Path.GetTempPath(), "wte_batch_" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(tempDir);

    var batchResults = new List<object>();

    // Save all uploads to temp first
    var saved = new List<(IFormFile Form, string TempPath)>();
    foreach (var file in files)
    {
        if (file.Length == 0) continue;
        var path = Path.Combine(tempDir, Path.GetFileName(file.FileName));
        await using var stream = File.Create(path);
        await file.CopyToAsync(stream, ct);
        saved.Add((file, path));
    }

    // Process in parallel, bounded by DegreeOfParallelism
    var sem = new SemaphoreSlim(opts.DegreeOfParallelism);
    var tasks = saved.Select(async item =>
    {
        await sem.WaitAsync(ct);
        try
        {
            var ext = Path.GetExtension(item.Form.FileName).ToLowerInvariant();
            if (ext == ".zip")
            {
                var zipResults = await zipService.ProcessZipAsync(item.TempPath, ct);
                return (object)new
                {
                    source = item.Form.FileName,
                    type = "zip",
                    entryCount = zipResults.Count,
                    results = zipResults
                };
            }
            var result = await processor.ProcessAsync(item.TempPath, ct);
            return (object)result;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Batch item failed: {File}", item.Form.FileName);
            return (object)new { source = item.Form.FileName, error = ex.Message };
        }
        finally
        {
            sem.Release();
        }
    });

    var completed = await Task.WhenAll(tasks);
    Directory.Delete(tempDir, recursive: true);

    return Results.Ok(completed);
})
.DisableAntiforgery();

// ── GET /api/config — expose limits to the UI ─────────────────────────────
app.MapGet("/api/config", (IOptions<ParserOptions> options) =>
{
    var o = options.Value;
    return Results.Ok(new
    {
        maxFilesPerBatch    = o.MaxFilesPerBatch,
        maxFileSizeMb       = o.MaxFileSizeBytes / 1024 / 1024,
        maxZipEntries       = o.MaxZipEntries,
        maxZipUncompressedMb = o.MaxZipUncompressedMb,
        supportedExtensions  = o.SupportedExtensions,
        degreeOfParallelism  = o.DegreeOfParallelism,
        allowedScanRoots     = o.AllowedScanRoots,   // empty = unrestricted
        pathRestrictionsEnabled = o.AllowedScanRoots.Length > 0
    });
});

// ── GET /api/drives — list available drives / volumes ─────────────────────
app.MapGet("/api/drives", () =>
{
    var drives = DriveInfo.GetDrives()
        .Where(d => d.IsReady)
        .Select(d => new
        {
            name        = d.Name,
            label       = d.VolumeLabel,
            type        = d.DriveType.ToString(),
            totalGb     = Math.Round(d.TotalSize  / 1_073_741_824.0, 1),
            freeGb      = Math.Round(d.AvailableFreeSpace / 1_073_741_824.0, 1),
            displayName = string.IsNullOrWhiteSpace(d.VolumeLabel)
                            ? d.Name
                            : $"{d.VolumeLabel} ({d.Name})"
        });
    return Results.Ok(drives);
});

// ── GET /api/browse — list subdirectories of a path ──────────────────────
app.MapGet("/api/browse", (string path, IOptions<ParserOptions> options) =>
{
    var fullPath = string.IsNullOrWhiteSpace(path) ? null : Path.GetFullPath(path);

    if (fullPath is null || !Directory.Exists(fullPath))
        return Results.NotFound(new { error = $"Directory not found: {path}" });

    if (!PathGuard.IsAllowed(fullPath, options.Value))
        return Results.Forbid();

    try
    {
        var dirs = Directory.GetDirectories(fullPath)
            .Select(d => new DirectoryInfo(d))
            .Where(d => !d.Attributes.HasFlag(FileAttributes.Hidden | FileAttributes.System))
            .Select(d => new { name = d.Name, fullPath = d.FullName })
            .ToList();

        var supportedExts = options.Value.SupportedExtensions
            .Select(e => "." + e.TrimStart('.'))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        supportedExts.Add(".zip");

        var fileCount = Directory
            .EnumerateFiles(fullPath, "*.*", SearchOption.TopDirectoryOnly)
            .Count(f => supportedExts.Contains(Path.GetExtension(f)));

        return Results.Ok(new { path = fullPath, subdirectories = dirs, fileCount });
    }
    catch (UnauthorizedAccessException)
    {
        return Results.Forbid();
    }
});

// ── POST /api/parse-path — parse a file by server-side path ───────────────
app.MapPost("/api/parse-path", async (
    ParsePathRequest req,
    DocumentProcessorService processor,
    ZipExpansionService zipService,
    IOptions<ParserOptions> options,
    CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(req.Path))
        return Results.BadRequest(new { error = "Path is required" });

    var fullPath = Path.GetFullPath(req.Path);

    if (!PathGuard.IsAllowed(fullPath, options.Value))
        return Results.Forbid();

    if (!File.Exists(fullPath))
        return Results.NotFound(new { error = $"File not found: {fullPath}" });

    var ext = Path.GetExtension(fullPath).ToLowerInvariant();
    if (ext == ".zip")
    {
        var zipResults = await zipService.ProcessZipAsync(fullPath, ct);
        return Results.Ok(new { source = fullPath, type = "zip", entryCount = zipResults.Count, results = zipResults });
    }

    var result = await processor.ProcessAsync(fullPath, ct);
    return Results.Ok(result);
})
.DisableAntiforgery();

// ── GET /api/scan-directory — scan a directory, stream results via SSE ────
app.MapGet("/api/scan-directory", async (
    string path,
    bool recursive,
    HttpContext http,
    DocumentProcessorService processor,
    ZipExpansionService zipService,
    IOptions<ParserOptions> options,
    ILogger<Program> logger,
    CancellationToken ct) =>
{
    var fullPath = string.IsNullOrWhiteSpace(path) ? null : Path.GetFullPath(path);

    if (fullPath is null || !Directory.Exists(fullPath))
    {
        http.Response.StatusCode = 400;
        await http.Response.WriteAsJsonAsync(new { error = $"Directory not found: {path}" }, ct);
        return;
    }

    if (!PathGuard.IsAllowed(fullPath, options.Value))
    {
        http.Response.StatusCode = 403;
        await http.Response.WriteAsJsonAsync(new { error = "Path is not in the allowed scan roots" }, ct);
        return;
    }

    var opts = options.Value;
    var supported = opts.SupportedExtensions
        .Select(e => "." + e.TrimStart('.').ToLowerInvariant())
        .ToHashSet(StringComparer.OrdinalIgnoreCase);
    supported.Add(".zip");
    path = fullPath; // use resolved path

    var searchOption = recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
    var files = Directory
        .EnumerateFiles(path, "*.*", searchOption)
        .Where(f => supported.Contains(Path.GetExtension(f)))
        .ToList();

    http.Response.Headers["Content-Type"]  = "text/event-stream";
    http.Response.Headers["Cache-Control"] = "no-cache";
    http.Response.Headers["X-Accel-Buffering"] = "no";

    var jsonOpts = new JsonSerializerOptions
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    async Task SendEventAsync(string eventType, object data)
    {
        var json = JsonSerializer.Serialize(data, jsonOpts);
        await http.Response.WriteAsync($"event: {eventType}\ndata: {json}\n\n", ct);
        await http.Response.Body.FlushAsync(ct);
    }

    await SendEventAsync("start", new { total = files.Count, path, recursive });

    int done = 0, succeeded = 0, failed = 0;
    var sem = new SemaphoreSlim(opts.DegreeOfParallelism);

    var tasks = files.Select(async filePath =>
    {
        await sem.WaitAsync(ct);
        try
        {
            object result;
            var ext = Path.GetExtension(filePath).ToLowerInvariant();
            if (ext == ".zip")
            {
                var zipResults = await zipService.ProcessZipAsync(filePath, ct);
                result = new { source = filePath, type = "zip", entryCount = zipResults.Count, results = zipResults };
                Interlocked.Add(ref succeeded, zipResults.Count(r => r.Result != null));
                Interlocked.Add(ref failed,    zipResults.Count(r => r.Error  != null));
            }
            else
            {
                var r = await processor.ProcessAsync(filePath, ct);
                result = r;
                Interlocked.Increment(ref succeeded);
            }

            var idx = Interlocked.Increment(ref done);
            await SendEventAsync("result", new { index = idx, total = files.Count, file = filePath, result });
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Scan failed: {File}", filePath);
            Interlocked.Increment(ref done);
            Interlocked.Increment(ref failed);
            await SendEventAsync("error", new { file = filePath, error = ex.Message });
        }
        finally
        {
            sem.Release();
        }
    });

    await Task.WhenAll(tasks);
    await SendEventAsync("done", new { total = files.Count, succeeded, failed });
});

// ── GET /api/health ────────────────────────────────────────────────────────
app.MapGet("/api/health", () => Results.Ok(new { status = "ok", utc = DateTimeOffset.UtcNow }));

app.Run();

// ── Records and helpers ────────────────────────────────────────────────────
record ParsePathRequest(string Path);

static class PathGuard
{
    public static bool IsAllowed(string fullPath, ParserOptions opts)
    {
        if (opts.AllowedScanRoots.Length == 0) return true;
        return opts.AllowedScanRoots.Any(root =>
            fullPath.StartsWith(Path.GetFullPath(root), StringComparison.OrdinalIgnoreCase));
    }
}
