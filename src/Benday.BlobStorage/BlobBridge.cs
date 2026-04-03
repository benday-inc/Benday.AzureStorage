using Azure.Storage.Blobs.Models;
using Benday.AzureStorage.Blobs;
using Benday.Common.Interfaces;

namespace Benday.BlobStorage;

/// <summary>
/// Connects an entity that implements IBlobOwner to its blob attachments
/// in Azure Storage. Works with any storage backend (Cosmos DB, Table Storage,
/// EF Core) — the entity just needs to implement IBlobOwner.
///
/// The blob path is always derived from IBlobOwner.GetBlobPrefix() so
/// upload paths and SAS token paths can never get out of sync.
/// </summary>
public class BlobBridge<T> where T : IBlobOwner
{
    private readonly IBlobRepository _blobs;

    public BlobBridge(IBlobRepository blobs)
    {
        _blobs = blobs;
    }

    public async Task<string> AttachAsync(
        T document, string filename, Stream content,
        IDictionary<string, string>? metadata = null)
    {
        var blobPath = $"{document.GetBlobPrefix()}{filename}";
        return await _blobs.UploadAsync(blobPath, content, metadata: metadata);
    }

    public async Task<string> AttachFileAsync(
        T document, string filename, string localFilePath,
        IDictionary<string, string>? metadata = null)
    {
        var blobPath = $"{document.GetBlobPrefix()}{filename}";
        return await _blobs.UploadFileAsync(
            blobPath, localFilePath, metadata: metadata);
    }

    public async Task<string> AttachBytesAsync(
        T document, string filename, byte[] content,
        IDictionary<string, string>? metadata = null)
    {
        var blobPath = $"{document.GetBlobPrefix()}{filename}";
        return await _blobs.UploadBytesAsync(
            blobPath, content, metadata: metadata);
    }

    public IAsyncEnumerable<BlobItem> ListAttachmentsAsync(T document)
    {
        return _blobs.ListBlobsAsync(document.GetBlobPrefix());
    }

    public Uri GetAttachmentSasUri(
        T document, string filename,
        TimeSpan? expiry = null,
        string? downloadFilename = null)
    {
        var blobPath = $"{document.GetBlobPrefix()}{filename}";
        return _blobs.GetSasUri(blobPath, expiry,
            contentDispositionFilename: downloadFilename);
    }

    public async Task DownloadAttachmentToFileAsync(
        T document, string filename, string localFilePath)
    {
        var blobPath = $"{document.GetBlobPrefix()}{filename}";
        await _blobs.DownloadToFileAsync(blobPath, localFilePath);
    }

    public async Task<BlobDownloadStreamingResult> DownloadAttachmentStreamAsync(
        T document, string filename)
    {
        var blobPath = $"{document.GetBlobPrefix()}{filename}";
        return await _blobs.DownloadStreamAsync(blobPath);
    }

    public async Task<byte[]> DownloadAttachmentBytesAsync(
        T document, string filename)
    {
        var blobPath = $"{document.GetBlobPrefix()}{filename}";
        return await _blobs.DownloadBytesAsync(blobPath);
    }

    public async Task<bool> AttachmentExistsAsync(
        T document, string filename)
    {
        var blobPath = $"{document.GetBlobPrefix()}{filename}";
        return await _blobs.ExistsAsync(blobPath);
    }

    public async Task DeleteAttachmentsAsync(
        T document, int maxConcurrency = 25)
    {
        await _blobs.DeleteByPrefixAsync(
            document.GetBlobPrefix(), maxConcurrency);
    }

    public async Task DeleteAttachmentAsync(
        T document, string filename)
    {
        var blobPath = $"{document.GetBlobPrefix()}{filename}";
        await _blobs.DeleteAsync(blobPath);
    }
}
