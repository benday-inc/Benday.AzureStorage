using Azure;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Sas;

namespace Benday.AzureStorage.Blobs;

public interface IBlobRepository
{
    string ContainerName { get; }

    Task<string> UploadAsync(string blobPath, Stream content,
        string? contentType = null,
        IDictionary<string, string>? metadata = null,
        bool overwrite = true);

    Task<string> UploadFileAsync(string blobPath, string localFilePath,
        IDictionary<string, string>? metadata = null,
        bool overwrite = true);

    Task<string> UploadBytesAsync(string blobPath, byte[] content,
        string? contentType = null,
        IDictionary<string, string>? metadata = null,
        bool overwrite = true);

    Task DownloadToFileAsync(string blobPath, string localFilePath);
    Task<BlobDownloadStreamingResult> DownloadStreamAsync(string blobPath);
    Task<BlobDownloadStreamingResult> DownloadStreamAsync(string blobPath, HttpRange range);
    Task<BlobProperties> GetPropertiesAsync(string blobPath);
    Task<byte[]> DownloadBytesAsync(string blobPath);

    IAsyncEnumerable<BlobItem> ListBlobsAsync(string prefix);
    Task<bool> ExistsAsync(string blobPath);

    Task DeleteAsync(string blobPath);
    Task DeleteByPrefixAsync(string prefix, int maxConcurrency = 25);

    Uri GetSasUri(string blobPath,
        TimeSpan? expiry = null,
        BlobSasPermissions permissions = BlobSasPermissions.Read,
        string? contentDispositionFilename = null);
}
