using Azure.Storage.Blobs.Models;
using Azure.Storage.Sas;
using Benday.AzureStorage.Blobs;
using Benday.Common.Interfaces;
using Moq;
using Xunit;

namespace Benday.AzureStorage.UnitTests;

public class BlobBridgeTests
{
    private readonly Mock<IBlobRepository> _mockBlobs;
    private readonly BlobBridge<TestBlobEntity> _sut;
    private readonly TestBlobEntity _entity;

    public BlobBridgeTests()
    {
        _mockBlobs = new Mock<IBlobRepository>();
        _sut = new BlobBridge<TestBlobEntity>(_mockBlobs.Object);
        _entity = new TestBlobEntity
        {
            TenantId = "tenant-1",
            EntityId = "entity-1"
        };
    }

    [Fact]
    public async Task AttachAsync_CallsUploadWithCorrectPath()
    {
        using var stream = new MemoryStream(new byte[] { 1, 2, 3 });
        var metadata = new Dictionary<string, string> { ["key"] = "value" };

        _mockBlobs
            .Setup(b => b.UploadAsync(
                "tenant-1/entity-1/test.pdf", stream,
                null, metadata, true, It.IsAny<CancellationToken>()))
            .ReturnsAsync("https://blob.url/test.pdf");

        var result = await _sut.AttachAsync(
            _entity, "test.pdf", stream, metadata: metadata);

        Assert.Equal("https://blob.url/test.pdf", result);
        _mockBlobs.Verify(b => b.UploadAsync(
            "tenant-1/entity-1/test.pdf", stream,
            null, metadata, true, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AttachFileAsync_CallsUploadFileWithCorrectPath()
    {
        _mockBlobs
            .Setup(b => b.UploadFileAsync(
                "tenant-1/entity-1/doc.txt", "/tmp/doc.txt",
                null, null, true, It.IsAny<CancellationToken>()))
            .ReturnsAsync("https://blob.url/doc.txt");

        var result = await _sut.AttachFileAsync(_entity, "doc.txt", "/tmp/doc.txt");

        Assert.Equal("https://blob.url/doc.txt", result);
        _mockBlobs.Verify(b => b.UploadFileAsync(
            "tenant-1/entity-1/doc.txt", "/tmp/doc.txt",
            null, null, true, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AttachBytesAsync_CallsUploadBytesWithCorrectPath()
    {
        var content = new byte[] { 10, 20, 30 };

        _mockBlobs
            .Setup(b => b.UploadBytesAsync(
                "tenant-1/entity-1/data.bin", content,
                null, null, true, It.IsAny<CancellationToken>()))
            .ReturnsAsync("https://blob.url/data.bin");

        var result = await _sut.AttachBytesAsync(_entity, "data.bin", content);

        Assert.Equal("https://blob.url/data.bin", result);
    }

    [Fact]
    public void ListAttachmentsAsync_CallsListBlobsWithPrefix()
    {
        var mockEnumerable = Mock.Of<IAsyncEnumerable<BlobItem>>();
        _mockBlobs
            .Setup(b => b.ListBlobsAsync("tenant-1/entity-1/"))
            .Returns(mockEnumerable);

        var result = _sut.ListAttachmentsAsync(_entity);

        Assert.Same(mockEnumerable, result);
        _mockBlobs.Verify(b => b.ListBlobsAsync("tenant-1/entity-1/"), Times.Once);
    }

    [Fact]
    public void GetAttachmentSasUri_CallsGetSasUriWithCorrectPath()
    {
        var expectedUri = new Uri("https://blob.url/sas?token=abc");
        _mockBlobs
            .Setup(b => b.GetSasUri(
                "tenant-1/entity-1/photo.jpg",
                It.IsAny<TimeSpan?>(),
                BlobSasPermissions.Read,
                "download.jpg"))
            .Returns(expectedUri);

        var result = _sut.GetAttachmentSasUri(
            _entity, "photo.jpg", downloadFilename: "download.jpg");

        Assert.Equal(expectedUri, result);
    }

    [Fact]
    public async Task DeleteAttachmentsAsync_CallsDeleteByPrefixWithEntityPrefix()
    {
        _mockBlobs
            .Setup(b => b.DeleteByPrefixAsync("tenant-1/entity-1/", 25))
            .Returns(Task.CompletedTask);

        await _sut.DeleteAttachmentsAsync(_entity);

        _mockBlobs.Verify(
            b => b.DeleteByPrefixAsync("tenant-1/entity-1/", 25), Times.Once);
    }

    [Fact]
    public async Task DeleteAttachmentAsync_CallsDeleteWithCorrectPath()
    {
        _mockBlobs
            .Setup(b => b.DeleteAsync("tenant-1/entity-1/file.txt"))
            .Returns(Task.CompletedTask);

        await _sut.DeleteAttachmentAsync(_entity, "file.txt");

        _mockBlobs.Verify(
            b => b.DeleteAsync("tenant-1/entity-1/file.txt"), Times.Once);
    }

    [Fact]
    public async Task AttachmentExistsAsync_CallsExistsWithCorrectPath()
    {
        _mockBlobs
            .Setup(b => b.ExistsAsync("tenant-1/entity-1/check.txt"))
            .ReturnsAsync(true);

        var result = await _sut.AttachmentExistsAsync(_entity, "check.txt");

        Assert.True(result);
        _mockBlobs.Verify(
            b => b.ExistsAsync("tenant-1/entity-1/check.txt"), Times.Once);
    }

    [Fact]
    public async Task DownloadAttachmentToFileAsync_CallsDownloadWithCorrectPath()
    {
        _mockBlobs
            .Setup(b => b.DownloadToFileAsync("tenant-1/entity-1/doc.pdf", "/tmp/doc.pdf"))
            .Returns(Task.CompletedTask);

        await _sut.DownloadAttachmentToFileAsync(_entity, "doc.pdf", "/tmp/doc.pdf");

        _mockBlobs.Verify(
            b => b.DownloadToFileAsync("tenant-1/entity-1/doc.pdf", "/tmp/doc.pdf"),
            Times.Once);
    }

    [Fact]
    public async Task DownloadAttachmentBytesAsync_CallsDownloadBytesWithCorrectPath()
    {
        var expected = new byte[] { 1, 2, 3 };
        _mockBlobs
            .Setup(b => b.DownloadBytesAsync("tenant-1/entity-1/data.bin"))
            .ReturnsAsync(expected);

        var result = await _sut.DownloadAttachmentBytesAsync(_entity, "data.bin");

        Assert.Equal(expected, result);
    }

    /// <summary>
    /// The evidence case: a client uploaded the file directly with a SAS, so the server
    /// stamps the content type it verified rather than trusting the uploader.
    /// </summary>
    [Fact]
    public async Task SetAttachmentHttpHeadersAsync_TargetsThePrefixedPath()
    {
        await _sut.SetAttachmentHttpHeadersAsync(
            _entity, "clip.webm", contentType: "video/webm", contentDisposition: "inline");

        _mockBlobs.Verify(b => b.SetHttpHeadersAsync(
            "tenant-1/entity-1/clip.webm", "video/webm", "inline",
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetAttachmentSasUriAsync_DelegatesToTheCredentialAwareOverload()
    {
        var expected = new Uri("https://blob.url/tenant-1/entity-1/shot.png?sig=abc");
        var expiry = TimeSpan.FromMinutes(5);

        _mockBlobs
            .Setup(b => b.GetSasUriAsync(
                "tenant-1/entity-1/shot.png", expiry, BlobSasPermissions.Read,
                null, true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var actual = await _sut.GetAttachmentSasUriAsync(
            _entity, "shot.png", expiry, inline: true);

        Assert.Equal(expected, actual);
    }

    [Fact]
    public async Task GetAttachmentPropertiesAsync_TargetsThePrefixedPath()
    {
        await _sut.GetAttachmentPropertiesAsync(_entity, "shot.png");

        _mockBlobs.Verify(b => b.GetPropertiesAsync(
            "tenant-1/entity-1/shot.png", It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// Reading the leading bytes of a large file without pulling the whole thing.
    /// </summary>
    [Fact]
    public async Task DownloadAttachmentStreamAsync_WithRange_PassesTheRangeThrough()
    {
        var range = new Azure.HttpRange(0, 512);

        await _sut.DownloadAttachmentStreamAsync(_entity, "clip.webm", range);

        _mockBlobs.Verify(b => b.DownloadStreamAsync(
            "tenant-1/entity-1/clip.webm", range,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// The bridge used to swallow the content type, so every attachment was typed purely
    /// by its file extension.
    /// </summary>
    [Fact]
    public async Task AttachAsync_ForwardsAnExplicitContentType()
    {
        using var stream = new MemoryStream(new byte[] { 1 });

        await _sut.AttachAsync(_entity, "shot", stream, contentType: "image/png");

        _mockBlobs.Verify(b => b.UploadAsync(
            "tenant-1/entity-1/shot", stream, "image/png", null, true,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    public class TestBlobEntity : IBlobOwner
    {
        public string TenantId { get; set; } = "tenant-1";
        public string EntityId { get; set; } = "entity-1";
        public string GetBlobPrefix() => $"{TenantId}/{EntityId}/";
    }
}
