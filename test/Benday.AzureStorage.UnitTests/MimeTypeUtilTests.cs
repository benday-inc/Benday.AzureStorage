using Benday.AzureStorage.Utilities;
using Xunit;

namespace Benday.AzureStorage.UnitTests;

public class MimeTypeUtilTests
{
    private readonly MimeTypeUtil _sut = new();

    [Theory]
    [InlineData("test.png", "image/png")]
    [InlineData("test.jpg", "image/jpeg")]
    [InlineData("test.mp4", "video/mp4")]
    [InlineData("test.pdf", "application/pdf")]
    [InlineData("test.json", "application/json")]
    [InlineData("test.html", "text/html")]
    [InlineData("test.css", "text/css")]
    [InlineData("test.js", "application/javascript")]
    public void GetContentType_FullFilename_ReturnsCorrectContentType(
        string filename, string expected)
    {
        var result = _sut.GetContentType(filename);
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(".png", "image/png")]
    [InlineData(".jpg", "image/jpeg")]
    [InlineData(".pdf", "application/pdf")]
    [InlineData(".json", "application/json")]
    public void GetContentType_BareExtension_ReturnsCorrectContentType(
        string extension, string expected)
    {
        var result = _sut.GetContentType(extension);
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("test.xyz123")]
    [InlineData(".unknownext")]
    public void GetContentType_UnknownExtension_ReturnsOctetStream(string input)
    {
        var result = _sut.GetContentType(input);
        Assert.Equal("application/octet-stream", result);
    }

    [Theory]
    [InlineData("image/png", ".png")]
    [InlineData("application/pdf", ".pdf")]
    [InlineData("text/html", ".htm")]
    public void GetExtension_KnownContentType_ReturnsExtension(
        string contentType, string expected)
    {
        var result = _sut.GetExtension(contentType);
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("PHOTO.PNG", "image/png")]
    [InlineData(".JpG", "image/jpeg")]
    [InlineData("archive.tar.gz", "application/x-gzip")]
    [InlineData("picture.webp", "image/webp")]
    [InlineData("font.woff2", "font/woff2")]
    [InlineData("zip", "application/x-zip-compressed")]
    public void GetContentType_MatchesTheBuiltInTable(string input, string expected)
    {
        var result = _sut.GetContentType(input);
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("IMAGE/PNG", ".png")]
    [InlineData("image/jpeg", ".jpe")]
    public void GetExtension_IgnoresCase_AndReturnsTheFirstListedExtension(
        string contentType, string expected)
    {
        var result = _sut.GetExtension(contentType);
        Assert.Equal(expected, result);
    }

    [Fact]
    public void GetExtension_UnknownContentType_ReturnsNull()
    {
        var result = _sut.GetExtension("application/x-totally-made-up");
        Assert.Null(result);
    }
}
