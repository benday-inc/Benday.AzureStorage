using System.Globalization;
using System.Text;
using System.Web;
using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Sas;
using Benday.AzureStorage.Configuration;
using Benday.AzureStorage.Utilities;
using Microsoft.Extensions.Logging;

namespace Benday.AzureStorage.Blobs;

/// <summary>
/// Azure Storage implementation of <see cref="IBlobRepository"/>. Each instance
/// targets a single blob container obtained from a <see cref="BlobServiceClient"/>.
/// Optionally creates the container on construction when the configuration
/// requests structure creation.
/// </summary>
public class BlobRepository : IBlobRepository
{
    private readonly BlobContainerClient _containerClient;
    private readonly AzureStorageConfig _config;
    private readonly IMimeTypeUtil _mimeTypeUtil;
    private readonly ILogger<BlobRepository> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="BlobRepository"/> class for the
    /// specified container. When <see cref="AzureStorageConfig.CreateStructures"/> is
    /// true, the container is created if it does not already exist.
    /// </summary>
    /// <param name="serviceClient">Blob service client used to obtain the container client.</param>
    /// <param name="config">Azure Storage configuration controlling behavior such as structure creation.</param>
    /// <param name="mimeTypeUtil">Utility used to infer content types from blob paths.</param>
    /// <param name="logger">Logger for diagnostic messages.</param>
    /// <param name="containerName">Name of the blob container this repository targets.</param>
    public BlobRepository(
        BlobServiceClient serviceClient,
        AzureStorageConfig config,
        IMimeTypeUtil mimeTypeUtil,
        ILogger<BlobRepository> logger,
        string containerName)
    {
        _config = config;
        _mimeTypeUtil = mimeTypeUtil;
        _logger = logger;
        ContainerName = containerName;
        _containerClient = serviceClient.GetBlobContainerClient(containerName);

        if (config.CreateStructures)
        {
            _containerClient.CreateIfNotExists();
        }
    }

    /// <inheritdoc />
    public string ContainerName { get; }

    /// <inheritdoc />
    public async Task<string> UploadAsync(
        string blobPath, Stream content,
        string? contentType = null,
        IDictionary<string, string>? metadata = null,
        bool overwrite = true)
    {
        var blobClient = _containerClient.GetBlobClient(blobPath);

        contentType ??= _mimeTypeUtil.GetContentType(blobPath);

        var options = new BlobUploadOptions
        {
            HttpHeaders = new BlobHttpHeaders { ContentType = contentType }
        };

        if (!overwrite)
        {
            options.Conditions = new BlobRequestConditions
            {
                IfNoneMatch = new ETag("*")
            };
        }

        await blobClient.UploadAsync(content, options);

        if (metadata != null && metadata.Count > 0)
        {
            var sanitized = SanitizeMetadata(metadata);
            await blobClient.SetMetadataAsync(sanitized);
        }

        _logger.LogDebug("Uploaded blob {BlobPath} to container {Container}", blobPath, ContainerName);

        return blobClient.Uri.ToString();
    }

    /// <inheritdoc />
    public async Task<string> UploadFileAsync(
        string blobPath, string localFilePath,
        IDictionary<string, string>? metadata = null,
        bool overwrite = true)
    {
        using var stream = File.OpenRead(localFilePath);
        return await UploadAsync(blobPath, stream, metadata: metadata, overwrite: overwrite);
    }

    /// <inheritdoc />
    public async Task<string> UploadBytesAsync(
        string blobPath, byte[] content,
        string? contentType = null,
        IDictionary<string, string>? metadata = null,
        bool overwrite = true)
    {
        using var stream = new MemoryStream(content);
        return await UploadAsync(blobPath, stream, contentType, metadata, overwrite);
    }

    /// <inheritdoc />
    public async Task DownloadToFileAsync(string blobPath, string localFilePath)
    {
        var blobClient = _containerClient.GetBlobClient(blobPath);
        await blobClient.DownloadToAsync(localFilePath);
    }

    /// <inheritdoc />
    public async Task<BlobDownloadStreamingResult> DownloadStreamAsync(string blobPath)
    {
        var blobClient = _containerClient.GetBlobClient(blobPath);
        var response = await blobClient.DownloadStreamingAsync();
        return response.Value;
    }

    /// <inheritdoc />
    public async Task<BlobDownloadStreamingResult> DownloadStreamAsync(string blobPath, HttpRange range)
    {
        var blobClient = _containerClient.GetBlobClient(blobPath);
        var response = await blobClient.DownloadStreamingAsync(new BlobDownloadOptions { Range = range });
        return response.Value;
    }

    /// <inheritdoc />
    public async Task<BlobProperties> GetPropertiesAsync(string blobPath)
    {
        var blobClient = _containerClient.GetBlobClient(blobPath);
        var response = await blobClient.GetPropertiesAsync();
        return response.Value;
    }

    /// <inheritdoc />
    public async Task<byte[]> DownloadBytesAsync(string blobPath)
    {
        var blobClient = _containerClient.GetBlobClient(blobPath);
        var response = await blobClient.DownloadContentAsync();
        return response.Value.Content.ToArray();
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<BlobItem> ListBlobsAsync(string prefix)
    {
        await foreach (var item in _containerClient
            .GetBlobsByHierarchyAsync(BlobTraits.None, BlobStates.None, default, prefix, default))
        {
            if (item.IsBlob)
            {
                yield return item.Blob;
            }
        }
    }

    /// <inheritdoc />
    public async Task<bool> ExistsAsync(string blobPath)
    {
        var blobClient = _containerClient.GetBlobClient(blobPath);
        var response = await blobClient.ExistsAsync();
        return response.Value;
    }

    /// <inheritdoc />
    public async Task DeleteAsync(string blobPath)
    {
        var blobClient = _containerClient.GetBlobClient(blobPath);
        await blobClient.DeleteIfExistsAsync();
    }

    /// <inheritdoc />
    public async Task DeleteByPrefixAsync(string prefix, int maxConcurrency = 25)
    {
        using var semaphore = new SemaphoreSlim(maxConcurrency);
        var tasks = new List<Task>();

        await foreach (var blob in ListBlobsAsync(prefix))
        {
            await semaphore.WaitAsync();
            tasks.Add(Task.Run(async () =>
            {
                try
                {
                    await DeleteAsync(blob.Name);
                }
                finally
                {
                    semaphore.Release();
                }
            }));
        }

        await Task.WhenAll(tasks);
    }

    /// <inheritdoc />
    public Uri GetSasUri(
        string blobPath,
        TimeSpan? expiry = null,
        BlobSasPermissions permissions = BlobSasPermissions.Read,
        string? contentDispositionFilename = null)
    {
        var blobClient = _containerClient.GetBlobClient(blobPath);

        var sasBuilder = new BlobSasBuilder
        {
            BlobContainerName = ContainerName,
            BlobName = blobPath,
            Resource = "b",
            ExpiresOn = DateTimeOffset.UtcNow.Add(expiry ?? TimeSpan.FromHours(1))
        };

        sasBuilder.SetPermissions(permissions);

        var sasUri = blobClient.GenerateSasUri(sasBuilder);

        if (!string.IsNullOrEmpty(contentDispositionFilename))
        {
            var uriBuilder = new UriBuilder(sasUri);
            var query = HttpUtility.ParseQueryString(uriBuilder.Query);
            query["rscd"] = $"attachment; filename=\"{contentDispositionFilename}\"";
            uriBuilder.Query = query.ToString();
            return uriBuilder.Uri;
        }

        return sasUri;
    }

    private static IDictionary<string, string> SanitizeMetadata(
        IDictionary<string, string> metadata)
    {
        var sanitized = new Dictionary<string, string>();

        foreach (var kvp in metadata)
        {
            sanitized[StripNonAscii(kvp.Key)] = StripNonAscii(kvp.Value);
        }

        return sanitized;
    }

    internal static string StripNonAscii(string input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return input;
        }

        var normalized = input.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);

        foreach (var c in normalized)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(c);

            if (c <= 127 && category != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(c);
            }
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}
