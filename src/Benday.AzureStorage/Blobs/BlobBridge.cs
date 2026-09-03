using Azure;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Sas;
using Benday.Common.Interfaces;

namespace Benday.AzureStorage.Blobs;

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
    /// <param name="contentType">
    /// Optional content type for the attachment. When null, the content type is inferred
    /// from the filename's extension, so give the filename a real extension or the
    /// attachment is served as application/octet-stream.
    /// </param>
    /// <param name="metadata">Optional metadata key/value pairs to set on the blob.</param>
    /// <param name="cancellationToken">Token used to cancel the upload.</param>
    /// <returns>The absolute URI of the uploaded attachment.</returns>
    public async Task<string> AttachAsync(
        T document, string filename, Stream content,
        string? contentType = null,
        IDictionary<string, string>? metadata = null,
        CancellationToken cancellationToken = default)
    {
        return await _blobs.UploadAsync(
            BlobPath(document, filename), content, contentType, metadata,
            cancellationToken: cancellationToken);
    }

    /// <summary>
    /// Attaches a local file to the document by uploading its contents as a blob
    /// under the document's blob prefix.
    /// </summary>
    /// <param name="document">The owning document whose blob prefix determines the path.</param>
    /// <param name="filename">The attachment filename, appended to the document's blob prefix.</param>
    /// <param name="localFilePath">Path to the local file whose contents are uploaded.</param>
    /// <param name="contentType">
    /// Optional content type for the attachment. When null, it is inferred from the
    /// filename's extension.
    /// </param>
    /// <param name="metadata">Optional metadata key/value pairs to set on the blob.</param>
    /// <param name="cancellationToken">Token used to cancel the upload.</param>
    /// <returns>The absolute URI of the uploaded attachment.</returns>
    public async Task<string> AttachFileAsync(
        T document, string filename, string localFilePath,
        string? contentType = null,
        IDictionary<string, string>? metadata = null,
        CancellationToken cancellationToken = default)
    {
        return await _blobs.UploadFileAsync(
            BlobPath(document, filename), localFilePath, contentType, metadata,
            cancellationToken: cancellationToken);
    }

    /// <summary>
    /// Attaches a byte array to the document by uploading it as a blob under the
    /// document's blob prefix.
    /// </summary>
    /// <param name="document">The owning document whose blob prefix determines the path.</param>
    /// <param name="filename">The attachment filename, appended to the document's blob prefix.</param>
    /// <param name="content">Bytes to upload as the attachment content.</param>
    /// <param name="contentType">
    /// Optional content type for the attachment. When null, it is inferred from the
    /// filename's extension.
    /// </param>
    /// <param name="metadata">Optional metadata key/value pairs to set on the blob.</param>
    /// <param name="cancellationToken">Token used to cancel the upload.</param>
    /// <returns>The absolute URI of the uploaded attachment.</returns>
    public async Task<string> AttachBytesAsync(
        T document, string filename, byte[] content,
        string? contentType = null,
        IDictionary<string, string>? metadata = null,
        CancellationToken cancellationToken = default)
    {
        return await _blobs.UploadBytesAsync(
            BlobPath(document, filename), content, contentType, metadata,
            cancellationToken: cancellationToken);
    }

    /// <summary>
    /// Lists all blob attachments stored under the document's blob prefix.
    /// </summary>
    /// <param name="document">The owning document whose blob prefix is used to filter attachments.</param>
    /// <param name="cancellationToken">Token used to cancel the enumeration.</param>
    /// <returns>An asynchronous stream of the document's attachment blob items.</returns>
    public IAsyncEnumerable<BlobItem> ListAttachmentsAsync(
        T document, CancellationToken cancellationToken = default)
    {
        return _blobs.ListBlobsAsync(document.GetBlobPrefix(), cancellationToken);
    }

    /// <summary>
    /// Generates a shared access signature (SAS) URI granting temporary access to
    /// one of the document's attachments.
    /// </summary>
    /// <param name="document">The owning document whose blob prefix determines the path.</param>
    /// <param name="filename">The attachment filename, appended to the document's blob prefix.</param>
    /// <param name="expiry">Optional lifetime for the SAS token. When null, a default of one hour is used.</param>
    /// <param name="downloadFilename">
    /// Optional filename used to set a content-disposition header so the attachment is
    /// served with the given filename.
    /// </param>
    /// <param name="permissions">Permissions granted by the SAS token. Defaults to read-only access.</param>
    /// <param name="inline">
    /// When true the attachment is served inline rather than as a download, so a browser
    /// renders it in place. Required for an image or video the page displays.
    /// </param>
    /// <returns>A SAS URI that can be used to access the attachment.</returns>
    /// <remarks>
    /// Requires a shared-key credential. Under a token credential such as a managed
    /// identity, use <see cref="GetAttachmentSasUriAsync"/> instead.
    /// </remarks>
    public Uri GetAttachmentSasUri(
        T document, string filename,
        TimeSpan? expiry = null,
        string? downloadFilename = null,
        BlobSasPermissions permissions = BlobSasPermissions.Read,
        bool inline = false)
    {
        return _blobs.GetSasUri(
            BlobPath(document, filename), expiry, permissions, downloadFilename, inline);
    }

    /// <summary>
    /// Generates a SAS URI for one of the document's attachments using whichever
    /// mechanism the configured credential supports: a service SAS with a shared key,
    /// and a user-delegation SAS with a token credential such as a managed identity.
    /// </summary>
    /// <param name="document">The owning document whose blob prefix determines the path.</param>
    /// <param name="filename">The attachment filename, appended to the document's blob prefix.</param>
    /// <param name="expiry">Optional lifetime for the SAS token. When null, a default of one hour is used.</param>
    /// <param name="downloadFilename">
    /// Optional filename used to set a content-disposition header on the response.
    /// </param>
    /// <param name="permissions">Permissions granted by the SAS token. Defaults to read-only access.</param>
    /// <param name="inline">
    /// When true the attachment is served inline rather than as a download.
    /// </param>
    /// <param name="cancellationToken">Token used to cancel the delegation key request.</param>
    /// <returns>A SAS URI that can be used to access the attachment.</returns>
    public async Task<Uri> GetAttachmentSasUriAsync(
        T document, string filename,
        TimeSpan? expiry = null,
        string? downloadFilename = null,
        BlobSasPermissions permissions = BlobSasPermissions.Read,
        bool inline = false,
        CancellationToken cancellationToken = default)
    {
        return await _blobs.GetSasUriAsync(
            BlobPath(document, filename), expiry, permissions, downloadFilename, inline,
            cancellationToken);
    }

    /// <summary>
    /// Retrieves the system properties and metadata of one of the document's attachments.
    /// Use this to read facts the storage account itself recorded, such as the size and
    /// last-modified time of a file uploaded directly by a client holding a SAS.
    /// </summary>
    /// <param name="document">The owning document whose blob prefix determines the path.</param>
    /// <param name="filename">The attachment filename, appended to the document's blob prefix.</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>The properties of the attachment.</returns>
    public async Task<BlobProperties> GetAttachmentPropertiesAsync(
        T document, string filename,
        CancellationToken cancellationToken = default)
    {
        return await _blobs.GetPropertiesAsync(
            BlobPath(document, filename), cancellationToken);
    }

    /// <summary>
    /// Sets the content type and/or content disposition on one of the document's
    /// attachments, preserving the headers not supplied. Use this after a client
    /// uploaded the file directly, to stamp the content type the server verified rather
    /// than the one the uploader declared.
    /// </summary>
    /// <param name="document">The owning document whose blob prefix determines the path.</param>
    /// <param name="filename">The attachment filename, appended to the document's blob prefix.</param>
    /// <param name="contentType">The content type to set. When null, the existing value is kept.</param>
    /// <param name="contentDisposition">The content disposition to set. When null, the existing value is kept.</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>A task that completes when the headers have been set.</returns>
    public async Task SetAttachmentHttpHeadersAsync(
        T document, string filename,
        string? contentType = null,
        string? contentDisposition = null,
        CancellationToken cancellationToken = default)
    {
        await _blobs.SetHttpHeadersAsync(
            BlobPath(document, filename), contentType, contentDisposition, cancellationToken);
    }

    /// <summary>
    /// Downloads one of the document's attachments and writes its contents to a local file.
    /// </summary>
    /// <param name="document">The owning document whose blob prefix determines the path.</param>
    /// <param name="filename">The attachment filename, appended to the document's blob prefix.</param>
    /// <param name="localFilePath">Path to the local file to write the attachment contents to.</param>
    /// <param name="cancellationToken">Token used to cancel the download.</param>
    /// <returns>A task that completes when the download has finished.</returns>
    public async Task DownloadAttachmentToFileAsync(
        T document, string filename, string localFilePath,
        CancellationToken cancellationToken = default)
    {
        await _blobs.DownloadToFileAsync(
            BlobPath(document, filename), localFilePath, cancellationToken);
    }

    /// <summary>
    /// Downloads one of the document's attachments as a streaming result.
    /// </summary>
    /// <param name="document">The owning document whose blob prefix determines the path.</param>
    /// <param name="filename">The attachment filename, appended to the document's blob prefix.</param>
    /// <param name="cancellationToken">Token used to cancel the download.</param>
    /// <returns>A streaming result exposing the attachment content stream and details.</returns>
    public async Task<BlobDownloadStreamingResult> DownloadAttachmentStreamAsync(
        T document, string filename,
        CancellationToken cancellationToken = default)
    {
        return await _blobs.DownloadStreamAsync(
            BlobPath(document, filename), cancellationToken);
    }

    /// <summary>
    /// Downloads a specific byte range of one of the document's attachments as a
    /// streaming result. Use this to inspect the leading bytes of a file without
    /// pulling the whole thing, or to serve range requests for media playback.
    /// </summary>
    /// <param name="document">The owning document whose blob prefix determines the path.</param>
    /// <param name="filename">The attachment filename, appended to the document's blob prefix.</param>
    /// <param name="range">The byte range of the attachment to download.</param>
    /// <param name="cancellationToken">Token used to cancel the download.</param>
    /// <returns>A streaming result exposing the requested range of attachment content.</returns>
    public async Task<BlobDownloadStreamingResult> DownloadAttachmentStreamAsync(
        T document, string filename, HttpRange range,
        CancellationToken cancellationToken = default)
    {
        return await _blobs.DownloadStreamAsync(
            BlobPath(document, filename), range, cancellationToken);
    }

    /// <summary>
    /// Downloads one of the document's attachments and returns its contents as a byte array.
    /// </summary>
    /// <param name="document">The owning document whose blob prefix determines the path.</param>
    /// <param name="filename">The attachment filename, appended to the document's blob prefix.</param>
    /// <param name="cancellationToken">Token used to cancel the download.</param>
    /// <returns>The attachment content as a byte array.</returns>
    /// <remarks>
    /// This buffers the whole attachment in memory. Prefer
    /// <see cref="DownloadAttachmentStreamAsync(T, string, CancellationToken)"/> for
    /// anything large, such as video.
    /// </remarks>
    public async Task<byte[]> DownloadAttachmentBytesAsync(
        T document, string filename,
        CancellationToken cancellationToken = default)
    {
        return await _blobs.DownloadBytesAsync(
            BlobPath(document, filename), cancellationToken);
    }

    /// <summary>
    /// Determines whether an attachment with the given filename exists for the document.
    /// </summary>
    /// <param name="document">The owning document whose blob prefix determines the path.</param>
    /// <param name="filename">The attachment filename, appended to the document's blob prefix.</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>True if the attachment exists; otherwise false.</returns>
    public async Task<bool> AttachmentExistsAsync(
        T document, string filename,
        CancellationToken cancellationToken = default)
    {
        return await _blobs.ExistsAsync(
            BlobPath(document, filename), cancellationToken);
    }

    /// <summary>
    /// Deletes all attachments stored under the document's blob prefix, deleting
    /// them concurrently up to the specified concurrency limit.
    /// </summary>
    /// <param name="document">The owning document whose blob prefix identifies the attachments to delete.</param>
    /// <param name="maxConcurrency">Maximum number of concurrent delete operations.</param>
    /// <param name="cancellationToken">Token used to cancel the deletes.</param>
    /// <returns>A task that completes when all attachments have been deleted.</returns>
    public async Task DeleteAttachmentsAsync(
        T document, int maxConcurrency = 25,
        CancellationToken cancellationToken = default)
    {
        await _blobs.DeleteByPrefixAsync(
            document.GetBlobPrefix(), maxConcurrency, cancellationToken);
    }

    /// <summary>
    /// Deletes a single attachment with the given filename from the document if it exists.
    /// </summary>
    /// <param name="document">The owning document whose blob prefix determines the path.</param>
    /// <param name="filename">The attachment filename, appended to the document's blob prefix.</param>
    /// <param name="cancellationToken">Token used to cancel the delete.</param>
    /// <returns>A task that completes when the delete has finished.</returns>
    public async Task DeleteAttachmentAsync(
        T document, string filename,
        CancellationToken cancellationToken = default)
    {
        await _blobs.DeleteAsync(
            BlobPath(document, filename), cancellationToken);
    }

    /// <summary>
    /// Builds the full blob path for one of the document's attachments. Every method on
    /// the bridge goes through here so an upload path and the path a later read or SAS
    /// uses can never diverge.
    /// </summary>
    /// <remarks>
    /// The prefix is concatenated as the owner returned it, so an implementation of
    /// <see cref="IBlobOwner.GetBlobPrefix"/> that omits a trailing slash produces
    /// "prefixfilename" rather than "prefix/filename".
    /// </remarks>
    private static string BlobPath(T document, string filename)
    {
        return $"{document.GetBlobPrefix()}{filename}";
    }
}
