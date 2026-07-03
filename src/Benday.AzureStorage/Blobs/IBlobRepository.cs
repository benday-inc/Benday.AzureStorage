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
    /// <returns>The absolute URI of the uploaded blob.</returns>
    Task<string> UploadAsync(string blobPath, Stream content,
        string? contentType = null,
        IDictionary<string, string>? metadata = null,
        bool overwrite = true);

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
    /// <returns>The absolute URI of the uploaded blob.</returns>
    Task<string> UploadFileAsync(string blobPath, string localFilePath,
        IDictionary<string, string>? metadata = null,
        bool overwrite = true);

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
    /// <returns>The absolute URI of the uploaded blob.</returns>
    Task<string> UploadBytesAsync(string blobPath, byte[] content,
        string? contentType = null,
        IDictionary<string, string>? metadata = null,
        bool overwrite = true);

    /// <summary>
    /// Downloads a blob and writes its contents to a local file.
    /// </summary>
    /// <param name="blobPath">Path (name) of the blob within the container.</param>
    /// <param name="localFilePath">Path to the local file to write the blob contents to.</param>
    /// <returns>A task that completes when the download has finished.</returns>
    Task DownloadToFileAsync(string blobPath, string localFilePath);

    /// <summary>
    /// Downloads a blob as a streaming result.
    /// </summary>
    /// <param name="blobPath">Path (name) of the blob within the container.</param>
    /// <returns>A streaming result exposing the blob content stream and details.</returns>
    Task<BlobDownloadStreamingResult> DownloadStreamAsync(string blobPath);

    /// <summary>
    /// Downloads a specific byte range of a blob as a streaming result.
    /// </summary>
    /// <param name="blobPath">Path (name) of the blob within the container.</param>
    /// <param name="range">The byte range of the blob to download.</param>
    /// <returns>A streaming result exposing the requested range of blob content.</returns>
    Task<BlobDownloadStreamingResult> DownloadStreamAsync(string blobPath, HttpRange range);

    /// <summary>
    /// Retrieves the system properties and metadata of a blob.
    /// </summary>
    /// <param name="blobPath">Path (name) of the blob within the container.</param>
    /// <returns>The properties of the blob.</returns>
    Task<BlobProperties> GetPropertiesAsync(string blobPath);

    /// <summary>
    /// Downloads a blob and returns its contents as a byte array.
    /// </summary>
    /// <param name="blobPath">Path (name) of the blob within the container.</param>
    /// <returns>The blob content as a byte array.</returns>
    Task<byte[]> DownloadBytesAsync(string blobPath);

    /// <summary>
    /// Enumerates the blobs in the container whose names start with the given prefix.
    /// </summary>
    /// <param name="prefix">Blob name prefix used to filter the results.</param>
    /// <returns>An asynchronous stream of matching blob items.</returns>
    IAsyncEnumerable<BlobItem> ListBlobsAsync(string prefix);

    /// <summary>
    /// Determines whether a blob exists at the specified path.
    /// </summary>
    /// <param name="blobPath">Path (name) of the blob within the container.</param>
    /// <returns>True if the blob exists; otherwise false.</returns>
    Task<bool> ExistsAsync(string blobPath);

    /// <summary>
    /// Deletes the blob at the specified path if it exists.
    /// </summary>
    /// <param name="blobPath">Path (name) of the blob within the container.</param>
    /// <returns>A task that completes when the delete has finished.</returns>
    Task DeleteAsync(string blobPath);

    /// <summary>
    /// Deletes all blobs whose names start with the given prefix, deleting
    /// them concurrently up to the specified concurrency limit.
    /// </summary>
    /// <param name="prefix">Blob name prefix identifying the blobs to delete.</param>
    /// <param name="maxConcurrency">Maximum number of concurrent delete operations.</param>
    /// <returns>A task that completes when all matching blobs have been deleted.</returns>
    Task DeleteByPrefixAsync(string prefix, int maxConcurrency = 25);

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
    /// Optional filename used to set a content-disposition attachment header on the
    /// response so the blob downloads with the given filename.
    /// </param>
    /// <returns>A SAS URI that can be used to access the blob.</returns>
    Uri GetSasUri(string blobPath,
        TimeSpan? expiry = null,
        BlobSasPermissions permissions = BlobSasPermissions.Read,
        string? contentDispositionFilename = null);
}
