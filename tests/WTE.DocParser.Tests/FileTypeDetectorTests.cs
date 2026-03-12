using FluentAssertions;
using WTE.DocParser.Core.Detection;
using Xunit;

namespace WTE.DocParser.Tests;

public class FileTypeDetectorTests
{
    private readonly FileTypeDetector _detector = new();

    [Theory]
    [InlineData("document.pdf", "application/pdf")]
    [InlineData("report.docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document")]
    [InlineData("data.csv", "text/csv")]
    [InlineData("page.html", "text/html")]
    [InlineData("config.json", "application/json")]
    public void Extension_fallback_returns_correct_mime(string filename, string expectedMime)
    {
        // Write a temp file with no magic bytes to force extension fallback
        var path = Path.Combine(Path.GetTempPath(), filename);
        File.WriteAllText(path, "placeholder content");

        try
        {
            var mime = _detector.Detect(path);
            mime.Should().Be(expectedMime);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Missing_file_returns_octet_stream()
    {
        var mime = _detector.Detect("/nonexistent/path/file.xyz");
        mime.Should().Be("application/octet-stream");
    }
}
