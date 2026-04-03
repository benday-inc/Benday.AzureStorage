using Benday.AzureStorage.Blobs;
using Xunit;

namespace Benday.AzureStorage.UnitTests;

public class BlobRepositoryMetadataSanitizationTests
{
    [Fact]
    public void StripNonAscii_AsciiOnly_ReturnsUnchanged()
    {
        var result = BlobRepository.StripNonAscii("hello world");
        Assert.Equal("hello world", result);
    }

    [Fact]
    public void StripNonAscii_WithDiacritics_StripsAccents()
    {
        var result = BlobRepository.StripNonAscii("café");
        Assert.Equal("cafe", result);
    }

    [Fact]
    public void StripNonAscii_WithUmlaut_StripsAccent()
    {
        var result = BlobRepository.StripNonAscii("über");
        Assert.Equal("uber", result);
    }

    [Fact]
    public void StripNonAscii_WithNonLatinCharacters_RemovesThem()
    {
        var result = BlobRepository.StripNonAscii("hello日本語");
        Assert.Equal("hello", result);
    }

    [Fact]
    public void StripNonAscii_EmptyString_ReturnsEmpty()
    {
        var result = BlobRepository.StripNonAscii(string.Empty);
        Assert.Equal(string.Empty, result);
    }

    [Fact]
    public void StripNonAscii_NullString_ReturnsNull()
    {
        var result = BlobRepository.StripNonAscii(null!);
        Assert.Null(result);
    }
}
