using System.Net;
using System.Text;
using Azure;
using Azure.Storage.Sas;
using Benday.AzureStorage.Blobs;

namespace Benday.AzureStorage.IntegrationTests;

/// <summary>
/// Exercises the user-delegation SAS path against a real emulator. These are the tests that
/// matter for anything authenticating with a managed identity, because the service-SAS path
/// cannot run at all without a shared account key.
/// </summary>
public class UserDelegationSasTests : IClassFixture<AzuriteFixture>
{
    private const string ContainerName = "delegation-sas-tests";

    private readonly AzuriteFixture _fixture;

    public UserDelegationSasTests(AzuriteFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public void ATokenCredentialClientCannotGenerateAServiceSas()
    {
        Assert.SkipUnless(_fixture.IsAvailable, _fixture.SkipReason);

        var repository = _fixture.CreateRepository(ContainerName);

        // This is the whole reason the delegation path exists: without a shared key there
        // is no service SAS to be had, and GetSasUri would throw.
        Assert.False(repository.CanGenerateSasUri);
    }

    [Fact]
    public async Task AReadSas_ServesTheBlobContent()
    {
        Assert.SkipUnless(_fixture.IsAvailable, _fixture.SkipReason);

        var repository = _fixture.CreateRepository(ContainerName);
        var bridge = new BlobBridge<TestRunStub>(repository);
        var run = new TestRunStub();

        var expected = "the pixels, timestamped";

        await bridge.AttachBytesAsync(
            run, "evidence.txt", Encoding.UTF8.GetBytes(expected), "text/plain");

        var sasUri = await bridge.GetAttachmentSasUriAsync(
            run, "evidence.txt", TimeSpan.FromMinutes(5));

        var response = await _fixture.GetAsync(sasUri);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(expected, await response.Content.ReadAsStringAsync());

        await bridge.DeleteAttachmentsAsync(run);
    }

    /// <summary>
    /// A read-only link must not be usable to write, or a link handed to a browser would be
    /// a write capability on the container.
    /// </summary>
    [Fact]
    public async Task AReadSas_CannotWrite()
    {
        Assert.SkipUnless(_fixture.IsAvailable, _fixture.SkipReason);

        var repository = _fixture.CreateRepository(ContainerName);
        var run = new TestRunStub();
        var blobPath = $"{run.GetBlobPrefix()}readonly.txt";

        await repository.UploadBytesAsync(
            blobPath, Encoding.UTF8.GetBytes("original"), "text/plain");

        var readSas = await repository.GetUserDelegationSasUriAsync(
            blobPath, TimeSpan.FromMinutes(5), BlobSasPermissions.Read);

        using var content = new StringContent("overwritten");
        content.Headers.Add("x-ms-blob-type", "BlockBlob");

        using var client = new HttpClient(new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback =
                HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
        });

        var writeAttempt = await client.PutAsync(readSas, content);

        Assert.NotEqual(HttpStatusCode.Created, writeAttempt.StatusCode);

        await repository.DeleteByPrefixAsync(run.GetBlobPrefix());
    }

    /// <summary>
    /// The upload half of the evidence flow: a client that never sees an account key writes
    /// straight to storage with a short-lived, blob-scoped link.
    /// </summary>
    [Fact]
    public async Task AWriteSas_LetsAClientUploadDirectly()
    {
        Assert.SkipUnless(_fixture.IsAvailable, _fixture.SkipReason);

        var repository = _fixture.CreateRepository(ContainerName);
        var run = new TestRunStub();
        var blobPath = $"{run.GetBlobPrefix()}uploaded-by-client.txt";

        var writeSas = await repository.GetUserDelegationSasUriAsync(
            blobPath,
            TimeSpan.FromMinutes(15),
            BlobSasPermissions.Create | BlobSasPermissions.Write);

        using var client = new HttpClient(new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback =
                HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
        });

        using var content = new StringContent("uploaded without an account key");
        content.Headers.Add("x-ms-blob-type", "BlockBlob");

        var uploadResponse = await client.PutAsync(writeSas, content);

        Assert.Equal(HttpStatusCode.Created, uploadResponse.StatusCode);

        // The server can now read back the facts storage recorded, which is how upload
        // metadata stays captured rather than declared by the uploader.
        var properties = await repository.GetPropertiesAsync(blobPath);

        Assert.True(properties.ContentLength > 0);
        Assert.True(properties.LastModified > DateTimeOffset.MinValue);

        await repository.DeleteByPrefixAsync(run.GetBlobPrefix());
    }

    /// <summary>
    /// Stamping the verified content type after a direct upload, and confirming the blob is
    /// then served with it.
    /// </summary>
    [Fact]
    public async Task SetHttpHeaders_StampsTheContentTypeServedToClients()
    {
        Assert.SkipUnless(_fixture.IsAvailable, _fixture.SkipReason);

        var repository = _fixture.CreateRepository(ContainerName);
        var bridge = new BlobBridge<TestRunStub>(repository);
        var run = new TestRunStub();

        // No extension, so the inferred type is the generic fallback.
        await bridge.AttachBytesAsync(run, "screenshot", [0x89, 0x50, 0x4E, 0x47]);

        var before = await bridge.GetAttachmentPropertiesAsync(run, "screenshot");
        Assert.Equal("application/octet-stream", before.ContentType);

        await bridge.SetAttachmentHttpHeadersAsync(
            run, "screenshot", contentType: "image/png", contentDisposition: "inline");

        var after = await bridge.GetAttachmentPropertiesAsync(run, "screenshot");
        Assert.Equal("image/png", after.ContentType);
        Assert.Equal("inline", after.ContentDisposition);
        Assert.Equal(before.ContentLength, after.ContentLength);

        await bridge.DeleteAttachmentsAsync(run);
    }

    /// <summary>
    /// Reading the leading bytes only. This is how a server sniffs the real type of a file
    /// someone else uploaded without pulling a whole video across the wire.
    /// </summary>
    [Fact]
    public async Task ARangedDownload_ReturnsOnlyTheRequestedBytes()
    {
        Assert.SkipUnless(_fixture.IsAvailable, _fixture.SkipReason);

        var repository = _fixture.CreateRepository(ContainerName);
        var bridge = new BlobBridge<TestRunStub>(repository);
        var run = new TestRunStub();

        var payload = Encoding.UTF8.GetBytes("HEADERBYTES" + new string('x', 5000));

        await bridge.AttachBytesAsync(run, "clip.bin", payload);

        var result = await bridge.DownloadAttachmentStreamAsync(
            run, "clip.bin", new HttpRange(0, 11));

        using var reader = new StreamReader(result.Content);
        var leading = await reader.ReadToEndAsync();

        Assert.Equal("HEADERBYTES", leading);

        await bridge.DeleteAttachmentsAsync(run);
    }

    /// <summary>
    /// The bridge derives every path from the owner's prefix, so what was uploaded under a
    /// run is exactly what a SAS for that run addresses.
    /// </summary>
    [Fact]
    public async Task TheBridgeRoundTripsThroughTheOwnersPrefix()
    {
        Assert.SkipUnless(_fixture.IsAvailable, _fixture.SkipReason);

        var repository = _fixture.CreateRepository(ContainerName);
        var bridge = new BlobBridge<TestRunStub>(repository);
        var run = new TestRunStub();

        await bridge.AttachBytesAsync(run, "one.txt", "1"u8.ToArray(), "text/plain");
        await bridge.AttachBytesAsync(run, "two.txt", "2"u8.ToArray(), "text/plain");

        var names = new List<string>();

        await foreach (var item in bridge.ListAttachmentsAsync(run))
        {
            names.Add(item.Name);
        }

        Assert.Equal(2, names.Count);
        Assert.All(names, name => Assert.StartsWith(run.GetBlobPrefix(), name));

        await bridge.DeleteAttachmentsAsync(run);

        Assert.False(await bridge.AttachmentExistsAsync(run, "one.txt"));
    }
}
