namespace WTE.DocParser.Core.Configuration;

public class ParserOptions
{
    public const string SectionName = "Parser";

    public string InputDirectory { get; set; } = "./input";
    public string OutputDirectory { get; set; } = "./output";
    public string RulesDirectory { get; set; } = "./rules";
    public string AuditLogPath { get; set; } = "./logs/audit.jsonl";

    /// <summary>Number of concurrent document processing workers.</summary>
    public int DegreeOfParallelism { get; set; } = Environment.ProcessorCount;

    /// <summary>Bounded channel capacity between ingestion and workers.</summary>
    public int ChannelCapacity { get; set; } = 100;

    /// <summary>Per-document processing timeout in seconds.</summary>
    public int DocumentTimeoutSeconds { get; set; } = 60;

    /// <summary>Maximum file size in bytes to process (default 100 MB).</summary>
    public long MaxFileSizeBytes { get; set; } = 100 * 1024 * 1024;

    /// <summary>
    /// Supported file extensions. Intentionally empty default — must be set in appsettings.json
    /// to avoid .NET configuration array-append doubling.
    /// </summary>
    public string[] SupportedExtensions { get; set; } = [];

    /// <summary>
    /// Optional whitelist of allowed root paths for directory scanning.
    /// Empty = allow any path the process can read (including external drives and UNC shares).
    /// Example: ["C:\\Documents", "D:\\", "\\\\NAS\\share"]
    /// </summary>
    public string[] AllowedScanRoots { get; set; } = [];

    /// <summary>Max files accepted in a single batch upload request (web API).</summary>
    public int MaxFilesPerBatch { get; set; } = 50;

    /// <summary>Max entries allowed inside a single ZIP archive.</summary>
    public int MaxZipEntries { get; set; } = 100;

    /// <summary>Max total uncompressed size of a ZIP archive in MB (zip-bomb guard).</summary>
    public long MaxZipUncompressedMb { get; set; } = 500;
}
