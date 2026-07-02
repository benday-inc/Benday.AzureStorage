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
/// <typeparam name="T">
/// The entity type that owns the blob attachments. Must implement
/// <see cref="IBlobOwner"/> so the bridge can derive the blob path prefix.
/// </typeparam>
public class BlobBridge<T> where T : IBlobOwner
{
    private readonly IBlobRepository _blobs;

    /// <summary>
    /// Initializes a new instance of the <see cref="BlobBridge{T}"/> class.
    /// </summary>
    /// <param name="blobs">The blob repository used to store and retrieve attachments.</param>
    public BlobBridge(IBlobRepository blobs)
    {
        _blobs = blobs;
    }

    /// <summary>
    /// Attaches a stream to the document by uploading it as a blob under the
    /// document's blob prefix.
    /// </summary>
    /// <param name="document">The owning document whose blob prefix determines the path.</param>
    /// <param name="filename">The attachment filename, appended to the document's blob prefix.</param>
    /// <param name="content">Stream containing the attachment content.</param>
    /// <param name="metadata">Optional metadata key/value pairs to set on the blob.</param>
    /// <returns>The absolute URI of the uploaded attachment.</returns>
    public async Task<string> AttachAsync(
        T document, string filename, Stream content,
        IDictionary<string, string>? metadata = null)
    {
        var blobPath = $"{document.GetBlobPrefix()}{filename}";
        return await _blobs.UploadAsync(blobPath, content, metadata: metadata);
    }

    /// <summary>
    /// Attaches a local file to the document by uploading its contents as a blob
    /// under the document's blob prefix.
    /// </summary>
    /// <param name="document">The owning document whose blob prefix determines the path.</param>
    /// <param name="filename">The attachment filename, appended to the document's blob prefix.</param>
    /// <param name="localFilePath">Path to the local file whose contents are uploaded.</param>
    /// <param name="metadata">Optional metadata key/value pairs to set on the blob.</param>
    /// <returns>The absolute URI of the uploaded attachment.</returns>
    public async Task<string> AttachFileAsync(
        T document, string filename, string localFilePath,
        IDictionary<string, string>? metadata = null)
    {
        var blobPath = $"{document.GetBlobPrefix()}{filename}";
        return await _blobs.UploadFileAsync(
            blobPath, localFilePath, metadata: metadata);
    }

    /// <summary>
    /// Attaches a byte array to the document by uploading it as a blob under the
    /// document's blob prefix.
    /// </summary>
    /// <param name="document">The owning document whose blob prefix determines the path.</param>
    /// <param name="filename">The attachment filename, appended to the document's blob prefix.</param>
    /// <param name="content">Bytes to upload as the attachment content.</param>
    /// <param name="metadata">Optional metadata key/value pairs to set on the blob.</param>
    /// <returns>The absolute URI of the uploaded attachment.</returns>
    public async Task<string> AttachBytesAsync(
        T document, string filename, byte[] content,
        IDictionary<string, string>? metadata = null)
    {
        var blobPath = $"{document.GetBlobPrefix()}{filename}";
        return await _blobs.UploadBytesAsync(
            blobPath, content, metadata: metadata);
    }

    /// <summary>
    /// Lists all blob attachments stored under the document's blob prefix.
    /// </summary>
    /// <param name="document">The owning document whose blob prefix is used to filter attachments.</param>
    /// <returns>An asynchronous stream of the document's attachment blob items.</returns>
    public IAsyncEnumerable<BlobItem> ListAttachmentsAsync(T document)
    {
        return _blobs.ListBlobsAsync(document.GetBlobPrefix());
    }

    /// <summary>
    /// Generates a shared access signature (SAS) URI granting temporary access to
    /// one of the document's attachments.
    /// </summary>
    /// <param name="document">The owning document whose blob prefix determines the path.</param>
    /// <param name="filename">The attachment filename, appended to the document's blob prefix.</param>
    /// <param name="expiry">Optional lifetime for the SAS token. When null, a default of one hour is used.</param>
    /// <param name="downloadFilename">
    /// Optional filename used to set a content-disposition attachment header so the
    /// attachment downloads with the given filename.
    /// </param>
    /// <returns>A SAS URI that can be used to access the attachment.</returns>
    public Uri GetAttachmentSasUri(
        T document, string filename,
        TimeSpan? expiry = null,
        string? downloadFilename = null)
    {
        var blobPath = $"{document.GetBlobPrefix()}{filename}";
        return _blobs.GetSasUri(blobPath, expiry,
            contentDispositionFilename: downloadFilename);
    }

    /// <summary>
    /// Downloads one of the document's attachments and writes its contents to a local file.
    /// </summary>
    /// <param name="document">The owning document whose blob prefix determines the path.</param>
    /// <param name="filename">The attachment filename, appended to the document's blob prefix.</param>
    /// <param name="localFilePath">Path to the local file to write the attachment contents to.</param>
    /// <returns>A task that completes when the download has finished.</returns>
    public async Task DownloadAttachmentToFileAsync(
        T document, string filename, string localFilePath)
    {
        var blobPath = $"{document.GetBlobPrefix()}{filename}";
        await _blobs.DownloadToFileAsync(blobPath, localFilePath);
    }

    /// <summary>
    /// Downloads one of the document's attachments as a streaming result.
    /// </summary>
    /// <param name="document">The owning document whose blob prefix determines the path.</param>
    /// <param name="filename">The attachment filename, appended to the document's blob prefix.</param>
    /// <returns>A streaming result exposing the attachment content stream and details.</returns>
    public async Task<BlobDownloadStreamingResult> DownloadAttachmentStreamAsync(
        T document, string filename)
    {
        var blobPath = $"{document.GetBlobPrefix()}{filename}";
        return await _blobs.DownloadStreamAsync(blobPath);
    }

    /// <summary>
    /// Downloads one of the document's attachments and returns its contents as a byte array.
    /// </summary>
    /// <param name="document">The owning document whose blob prefix determines the path.</param>
    /// <param name="filename">The attachment filename, appended to the document's blob prefix.</param>
    /// <returns>The attachment content as a byte array.</returns>
    public async Task<byte[]> DownloadAttachmentBytesAsync(
        T document, string filename)
    {
        var blobPath = $"{document.GetBlobPrefix()}{filename}";
        return await _blobs.DownloadBytesAsync(blobPath);
    }

    /// <summary>
    /// Determines whether an attachment with the given filename exists for the document.
    /// </summary>
    /// <param name="document">The owning document whose blob prefix determines the path.</param>
    /// <param name="filename">The attachment filename, appended to the document's blob prefix.</param>
    /// <returns>True if the attachment exists; otherwise false.</returns>
    public async Task<bool> AttachmentExistsAsync(
        T document, string filename)
    {
        var blobPath = $"{document.GetBlobPrefix()}{filename}";
        return await _blobs.ExistsAsync(blobPath);
    }

    /// <summary>
    /// Deletes all attachments stored under the document's blob prefix, deleting
    /// them concurrently up to the specified concurrency limit.
    /// </summary>
    /// <param name="document">The owning document whose blob prefix identifies the attachments to delete.</param>
    /// <param name="maxConcurrency">Maximum number of concurrent delete operations.</param>
    /// <returns>A task that completes when all attachments have been deleted.</returns>
    public async Task DeleteAttachmentsAsync(
        T document, int maxConcurrency = 25)
    {
        await _blobs.DeleteByPrefixAsync(
            document.GetBlobPrefix(), maxConcurrency);
    }

    /// <summary>
    /// Deletes a single attachment with the given filename from the document if it exists.
    /// </summary>
    /// <param name="document">The owning document whose blob prefix determines the path.</param>
    /// <param name="filename">The attachment filename, appended to the document's blob prefix.</param>
    /// <returns>A task that completes when the delete has finished.</returns>
    public async Task DeleteAttachmentAsync(
        T document, string filename)
    {
        var blobPath = $"{document.GetBlobPrefix()}{filename}";
        await _blobs.DeleteAsync(blobPath);
    }
}
