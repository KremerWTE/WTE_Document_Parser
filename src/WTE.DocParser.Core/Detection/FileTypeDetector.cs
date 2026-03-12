using WTE.DocParser.Core.Interfaces;

namespace WTE.DocParser.Core.Detection;

/// <summary>
/// Detects MIME type using magic bytes first, then extension fallback.
/// Replace the stub byte checks with MimeDetective library calls once NuGet is restored.
/// </summary>
public sealed class FileTypeDetector : IFileTypeDetector
{
    private static readonly Dictionary<string, string> ExtensionMap = new(StringComparer.OrdinalIgnoreCase)
    {
        // Documents
        [".pdf"]  = "application/pdf",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        [".txt"]  = "text/plain",
        [".csv"]  = "text/csv",
        [".html"] = "text/html",
        [".htm"]  = "text/html",
        [".xml"]  = "application/xml",
        [".json"] = "application/json",
        [".eml"]  = "message/rfc822",
        [".msg"]  = "application/vnd.ms-outlook",
        // CAD / Manufacturing
        [".stl"]  = "model/stl",
        [".step"] = "model/step",
        [".stp"]  = "model/step",
        [".dxf"]  = "image/vnd.dxf",
        [".gcode"]= "text/x-gcode",
        [".gc"]   = "text/x-gcode",
        [".nc"]   = "text/x-gcode",
        [".ngc"]  = "text/x-gcode",
        [".3mf"]  = "model/3mf",
        [".obj"]  = "model/obj",
        [".mf"]   = "text/plain",
        [".iges"] = "model/iges",
        [".igs"]  = "model/iges",
    };

    public string Detect(string filePath)
    {
        if (!File.Exists(filePath))
            return "application/octet-stream";

        var mimeFromBytes = DetectFromMagicBytes(filePath);
        if (mimeFromBytes is not null)
            return mimeFromBytes;

        var ext = Path.GetExtension(filePath);
        return ExtensionMap.GetValueOrDefault(ext, "application/octet-stream");
    }

    private static string? DetectFromMagicBytes(string filePath)
    {
        Span<byte> header = stackalloc byte[8];
        using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        var bytesRead = fs.Read(header);
        if (bytesRead < 4) return null;

        // PDF: %PDF
        if (header[0] == 0x25 && header[1] == 0x50 && header[2] == 0x44 && header[3] == 0x46)
            return "application/pdf";

        // ZIP-based (DOCX/XLSX/3MF/etc): PK\x03\x04
        if (header[0] == 0x50 && header[1] == 0x4B && header[2] == 0x03 && header[3] == 0x04)
        {
            var ext = Path.GetExtension(filePath).ToLowerInvariant();
            return ext switch
            {
                ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                ".3mf"  => "model/3mf",
                _       => "application/zip"
            };
        }

        // STEP: ISO-10303-21
        var headerText = System.Text.Encoding.ASCII.GetString(header[..Math.Min(bytesRead, 16)]);
        if (headerText.StartsWith("ISO-10303-21", StringComparison.OrdinalIgnoreCase))
            return "model/step";

        // UTF-8 BOM or plain text heuristic
        if (header[0] == 0xEF && header[1] == 0xBB && header[2] == 0xBF)
            return "text/plain";

        return null;
    }
}
