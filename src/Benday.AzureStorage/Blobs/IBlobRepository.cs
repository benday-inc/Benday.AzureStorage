using Azure;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Sas;

namespace Benday.AzureStorage.Blobs;

/// <summary>
/// Abstraction over a single Azure Storage blob container. Provides upload,
/// download, listing, existence checks, deletion, and SAS URI generation for
/// blobs within one container. A repository instance is scoped to one container.
/// </summary>
public interface IBlobRepository
{
    /// <summary>
    /// Name of the Azure Storage blob container that this repository targets.
    /// </summary>
    string ContainerName { get; }

    /// <summary>
    /// Uploads the contents of a stream to the specified blob path.
    /// </summary>
    /// <param name="blobPath">Path (name) of the blob within the container.</param>
    /// <param name="content">Stream containing the blob content to upload.</param>
    /// <param name="contentType">
    /// Optional content type for the blob. When null, the content type is
    /// inferred from the blob path's file extension.
    /// </param>
    /// <param name="metadata">Optional metadata key/value pairs to set on the blob.</param>
    /// <param name="overwrite">
    /// When true (default) an existing blob at the path is overwritten;
    /// when false the upload fails if a blob already exists at the path.
    /// </param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The absolute URI of the uploaded blob.</returns>
    Task<string> UploadAsync(string blobPath, Stream content,
        string? contentType = null,
        IDictionary<string, string>? metadata = null,
        bool overwrite = true,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Uploads the contents of a local file to the specified blob path.
    /// </summary>
    /// <param name="blobPath">Path (name) of the blob within the container.</param>
    /// <param name="localFilePath">Path to the local file whose contents are uploaded.</param>
    /// <param name="metadata">Optional metadata key/value pairs to set on the blob.</param>
    /// <param name="overwrite">
    /// When true (default) an existing blob at the path is overwritten;
    /// when false the upload fails if a blob already exists at the path.
    /// </param>
    /// <param name="contentType">
    /// Optional content type for the blob. When null, the content type is
    /// inferred from the blob path's file extension.
    /// </param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The absolute URI of the uploaded blob.</returns>
    Task<string> UploadFileAsync(string blobPath, string localFilePath,
        string? contentType = null,
        IDictionary<string, string>? metadata = null,
        bool overwrite = true,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Uploads a byte array to the specified blob path.
    /// </summary>
    /// <param name="blobPath">Path (name) of the blob within the container.</param>
    /// <param name="content">Bytes to upload as the blob content.</param>
    /// <param name="contentType">
    /// Optional content type for the blob. When null, the content type is
    /// inferred from the blob path's file extension.
    /// </param>
    /// <param name="metadata">Optional metadata key/value pairs to set on the blob.</param>
    /// <param name="overwrite">
    /// When true (default) an existing blob at the path is overwritten;
    /// when false the upload fails if a blob already exists at the path.
    /// </param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The absolute URI of the uploaded blob.</returns>
    Task<string> UploadBytesAsync(string blobPath, byte[] content,
        string? contentType = null,
        IDictionary<string, string>? metadata = null,
        bool overwrite = true,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Downloads a blob and writes its contents to a local file.
    /// </summary>
    /// <param name="blobPath">Path (name) of the blob within the container.</param>
    /// <param name="localFilePath">Path to the local file to write the blob contents to.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the download has finished.</returns>
    Task DownloadToFileAsync(string blobPath, string localFilePath,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Downloads a blob as a streaming result.
    /// </summary>
    /// <param name="blobPath">Path (name) of the blob within the container.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A streaming result exposing the blob content stream and details.</returns>
    Task<BlobDownloadStreamingResult> DownloadStreamAsync(string blobPath,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Downloads a specific byte range of a blob as a streaming result.
    /// </summary>
    /// <param name="blobPath">Path (name) of the blob within the container.</param>
    /// <param name="range">The byte range of the blob to download.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A streaming result exposing the requested range of blob content.</returns>
    Task<BlobDownloadStreamingResult> DownloadStreamAsync(string blobPath, HttpRange range,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves the system properties and metadata of a blob.
    /// </summary>
    /// <param name="blobPath">Path (name) of the blob within the container.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The properties of the blob.</returns>
    Task<BlobProperties> GetPropertiesAsync(string blobPath,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Downloads a blob and returns its contents as a byte array.
    /// </summary>
    /// <param name="blobPath">Path (name) of the blob within the container.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The blob content as a byte array.</returns>
    Task<byte[]> DownloadBytesAsync(string blobPath,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Enumerates the blobs in the container whose names start with the given prefix.
    /// </summary>
    /// <param name="prefix">Blob name prefix used to filter the results.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>An asynchronous stream of matching blob items.</returns>
    IAsyncEnumerable<BlobItem> ListBlobsAsync(string prefix,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Determines whether a blob exists at the specified path.
    /// </summary>
    /// <param name="blobPath">Path (name) of the blob within the container.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>True if the blob exists; otherwise false.</returns>
    Task<bool> ExistsAsync(string blobPath,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes the blob at the specified path if it exists.
    /// </summary>
    /// <param name="blobPath">Path (name) of the blob within the container.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when the delete has finished.</returns>
    Task DeleteAsync(string blobPath,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes all blobs whose names start with the given prefix, deleting
    /// them concurrently up to the specified concurrency limit.
    /// </summary>
    /// <param name="prefix">Blob name prefix identifying the blobs to delete.</param>
    /// <param name="maxConcurrency">Maximum number of concurrent delete operations.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A task that completes when all matching blobs have been deleted.</returns>
    Task DeleteByPrefixAsync(string prefix, int maxConcurrency = 25,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Generates a shared access signature (SAS) URI granting temporary access to a blob.
    /// </summary>
    /// <param name="blobPath">Path (name) of the blob within the container.</param>
    /// <param name="expiry">
    /// Optional lifetime for the SAS token. When null, a default of one hour is used.
    /// </param>
    /// <param name="permissions">
    /// Permissions granted by the SAS token. Defaults to read-only access.
    /// </param>
    /// <param name="contentDispositionFilename">
    /// Optional filename used to set a content-disposition header on the response so the
    /// blob is served with the given filename.
    /// </param>
    /// <param name="inline">
    /// When true the content-disposition is "inline" so browsers render the blob in place;
    /// when false (the default) it is "attachment" so the blob downloads. Only meaningful
    /// alongside <paramref name="contentDispositionFilename"/>, or on its own to request
    /// inline rendering without naming a file.
    /// </param>
    /// <returns>A SAS URI that can be used to access the blob.</returns>
    /// <remarks>
    /// Requires a client built with a shared key. Check <see cref="CanGenerateSasUri"/>
    /// first, or call <see cref="GetSasUriAsync"/> which picks the right mechanism.
    /// </remarks>
    Uri GetSasUri(string blobPath,
        TimeSpan? expiry = null,
        BlobSasPermissions permissions = BlobSasPermissions.Read,
        string? contentDispositionFilename = null,
        bool inline = false);

    /// <summary>
    /// Gets a value indicating whether this repository can generate a service SAS, which
    /// requires that the underlying client was built with a shared key. When false, use
    /// <see cref="GetUserDelegationSasUriAsync"/> or <see cref="GetSasUriAsync"/>.
    /// </summary>
    bool CanGenerateSasUri { get; }

    /// <summary>
    /// Generates a user-delegation SAS URI, signed with a delegation key obtained from
    /// Microsoft Entra ID rather than the account's shared key. This is the mechanism to
    /// use when the client authenticates with a managed identity or any other token
    /// credential, and it works against the Azurite emulator when Azurite is started with
    /// "--oauth basic" over HTTPS.
    /// </summary>
    /// <param name="blobPath">Path (name) of the blob within the container.</param>
    /// <param name="expiry">
    /// Optional lifetime for the SAS token. When null, a default of one hour is used.
    /// </param>
    /// <param name="permissions">
    /// Permissions granted by the SAS token. Defaults to read-only access.
    /// </param>
    /// <param name="contentDispositionFilename">
    /// Optional filename used to set a content-disposition header on the response.
    /// </param>
    /// <param name="inline">
    /// When true the content-disposition is "inline" rather than "attachment".
    /// </param>
    /// <param name="cancellationToken">Token used to cancel the delegation key request.</param>
    /// <returns>A SAS URI that can be used to access the blob.</returns>
    Task<Uri> GetUserDelegationSasUriAsync(string blobPath,
        TimeSpan? expiry = null,
        BlobSasPermissions permissions = BlobSasPermissions.Read,
        string? contentDispositionFilename = null,
        bool inline = false,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Generates a SAS URI using whichever mechanism the underlying credential supports:
    /// a service SAS when a shared key is available, and a user-delegation SAS otherwise.
    /// Callers that do not care which credential is configured should use this.
    /// </summary>
    /// <param name="blobPath">Path (name) of the blob within the container.</param>
    /// <param name="expiry">
    /// Optional lifetime for the SAS token. When null, a default of one hour is used.
    /// </param>
    /// <param name="permissions">
    /// Permissions granted by the SAS token. Defaults to read-only access.
    /// </param>
    /// <param name="contentDispositionFilename">
    /// Optional filename used to set a content-disposition header on the response.
    /// </param>
    /// <param name="inline">
    /// When true the content-disposition is "inline" rather than "attachment".
    /// </param>
    /// <param name="cancellationToken">Token used to cancel the delegation key request.</param>
    /// <returns>A SAS URI that can be used to access the blob.</returns>
    Task<Uri> GetSasUriAsync(string blobPath,
        TimeSpan? expiry = null,
        BlobSasPermissions permissions = BlobSasPermissions.Read,
        string? contentDispositionFilename = null,
        bool inline = false,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets the content type and/or content disposition headers on an existing blob,
    /// preserving any other headers already set. Useful after an upload performed
    /// elsewhere - by a browser holding a SAS, for example - where the server wants to
    /// stamp the content type it verified rather than trust what the uploader declared.
    /// </summary>
    /// <param name="blobPath">Path (name) of the blob within the container.</param>
    /// <param name="contentType">The content type to set. When null, the existing value is kept.</param>
    /// <param name="contentDisposition">The content disposition to set. When null, the existing value is kept.</param>
    /// <param name="cancellationToken">Token used to cancel the request.</param>
    /// <returns>A task that completes when the headers have been set.</returns>
    Task SetHttpHeadersAsync(string blobPath,
        string? contentType = null,
        string? contentDisposition = null,
        CancellationToken cancellationToken = default);
}
