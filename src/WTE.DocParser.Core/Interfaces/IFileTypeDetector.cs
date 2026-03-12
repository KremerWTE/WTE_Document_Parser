namespace WTE.DocParser.Core.Interfaces;

public interface IFileTypeDetector
{
    /// <summary>
    /// Returns the detected MIME type for the given file.
    /// Uses magic bytes first, then MIME type database, then extension fallback.
    /// </summary>
    string Detect(string filePath);
}
