using Benday.AzureStorage.Blobs;
using Xunit;

namespace Benday.AzureStorage.UnitTests;

/// <summary>
/// Content disposition is part of the signed SAS string, so it has to be built before the
/// token is generated rather than appended to the query afterwards. These cover the shape
/// of the header value itself.
/// </summary>
public class BlobContentDispositionTests
{
    [Fact]
    public void NoFilenameAndNotInline_ProducesNothing()
    {
        Assert.Null(BlobRepository.BuildContentDisposition(null, inline: false));
    }

    /// <summary>
    /// The case that makes an image or video render in a page rather than download.
    /// </summary>
    [Fact]
    public void NoFilenameButInline_ProducesInline()
    {
        Assert.Equal("inline", BlobRepository.BuildContentDisposition(null, inline: true));
    }

    [Fact]
    public void FilenameWithoutInline_ProducesAnAttachment()
    {
        Assert.Equal(
            "attachment; filename=\"evidence.png\"",
            BlobRepository.BuildContentDisposition("evidence.png", inline: false));
    }

    [Fact]
    public void FilenameWithInline_ProducesInlineWithTheName()
    {
        Assert.Equal(
            "inline; filename=\"evidence.png\"",
            BlobRepository.BuildContentDisposition("evidence.png", inline: true));
    }

    [Fact]
    public void WhitespaceFilename_IsTreatedAsNoFilename()
    {
        Assert.Null(BlobRepository.BuildContentDisposition("   ", inline: false));
        Assert.Equal("inline", BlobRepository.BuildContentDisposition("   ", inline: true));
    }
}
