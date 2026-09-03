using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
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
    private readonly BlobServiceClient _serviceClient;
    private readonly BlobContainerClient _containerClient;
    private readonly AzureStorageConfig _config;
    private readonly IMimeTypeUtil _mimeTypeUtil;
    private readonly ILogger<BlobRepository> _logger;

    private readonly SemaphoreSlim _delegationKeyLock = new(1, 1);
    private UserDelegationKey? _delegationKey;
    private DateTimeOffset _delegationKeyExpiresOn = DateTimeOffset.MinValue;

    /// <summary>
    /// How long a requested user-delegation key is asked to live. Keys may last up to
    /// seven days; a day keeps the cache useful without holding a long-lived credential.
    /// </summary>
    private static readonly TimeSpan DelegationKeyLifetime = TimeSpan.FromHours(24);

    /// <summary>
    /// How close to expiry a cached delegation key may get before it is refreshed.
    /// </summary>
    private static readonly TimeSpan DelegationKeyRefreshWindow = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Clock skew allowance applied to the start time of issued SAS tokens and
    /// delegation keys.
    /// </summary>
    private static readonly TimeSpan ClockSkew = TimeSpan.FromMinutes(5);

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
        _serviceClient = serviceClient;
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
        bool overwrite = true,
        CancellationToken cancellationToken = default)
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

        await blobClient.UploadAsync(content, options, cancellationToken);

        if (metadata != null && metadata.Count > 0)
        {
            var sanitized = SanitizeMetadata(metadata);
            await blobClient.SetMetadataAsync(sanitized, cancellationToken: cancellationToken);
        }

        _logger.LogDebug("Uploaded blob {BlobPath} to container {Container}", blobPath, ContainerName);

        return blobClient.Uri.ToString();
    }

    /// <inheritdoc />
    public async Task<string> UploadFileAsync(
        string blobPath, string localFilePath,
        string? contentType = null,
        IDictionary<string, string>? metadata = null,
        bool overwrite = true,
        CancellationToken cancellationToken = default)
    {
        using var stream = File.OpenRead(localFilePath);
        return await UploadAsync(
            blobPath, stream, contentType, metadata, overwrite, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<string> UploadBytesAsync(
        string blobPath, byte[] content,
        string? contentType = null,
        IDictionary<string, string>? metadata = null,
        bool overwrite = true,
        CancellationToken cancellationToken = default)
    {
        using var stream = new MemoryStream(content);
        return await UploadAsync(
            blobPath, stream, contentType, metadata, overwrite, cancellationToken);
    }

    /// <inheritdoc />
    public async Task DownloadToFileAsync(string blobPath, string localFilePath,
        CancellationToken cancellationToken = default)
    {
        var blobClient = _containerClient.GetBlobClient(blobPath);
        await blobClient.DownloadToAsync(localFilePath, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<BlobDownloadStreamingResult> DownloadStreamAsync(string blobPath,
        CancellationToken cancellationToken = default)
    {
        var blobClient = _containerClient.GetBlobClient(blobPath);
        var response = await blobClient.DownloadStreamingAsync(
            cancellationToken: cancellationToken);
        return response.Value;
    }

    /// <inheritdoc />
    public async Task<BlobDownloadStreamingResult> DownloadStreamAsync(string blobPath, HttpRange range,
        CancellationToken cancellationToken = default)
    {
        var blobClient = _containerClient.GetBlobClient(blobPath);
        var response = await blobClient.DownloadStreamingAsync(
            new BlobDownloadOptions { Range = range }, cancellationToken);
        return response.Value;
    }

    /// <inheritdoc />
    public async Task<BlobProperties> GetPropertiesAsync(string blobPath,
        CancellationToken cancellationToken = default)
    {
        var blobClient = _containerClient.GetBlobClient(blobPath);
        var response = await blobClient.GetPropertiesAsync(
            cancellationToken: cancellationToken);
        return response.Value;
    }

    /// <inheritdoc />
    public async Task<byte[]> DownloadBytesAsync(string blobPath,
        CancellationToken cancellationToken = default)
    {
        var blobClient = _containerClient.GetBlobClient(blobPath);
        var response = await blobClient.DownloadContentAsync(cancellationToken);
        return response.Value.Content.ToArray();
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<BlobItem> ListBlobsAsync(string prefix,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await foreach (var item in _containerClient
            .GetBlobsByHierarchyAsync(
                BlobTraits.None, BlobStates.None, default, prefix, cancellationToken))
        {
            if (item.IsBlob)
            {
                yield return item.Blob;
            }
        }
    }

    /// <inheritdoc />
    public async Task<bool> ExistsAsync(string blobPath,
        CancellationToken cancellationToken = default)
    {
        var blobClient = _containerClient.GetBlobClient(blobPath);
        var response = await blobClient.ExistsAsync(cancellationToken);
        return response.Value;
    }

    /// <inheritdoc />
    public async Task DeleteAsync(string blobPath,
        CancellationToken cancellationToken = default)
    {
        var blobClient = _containerClient.GetBlobClient(blobPath);
        await blobClient.DeleteIfExistsAsync(cancellationToken: cancellationToken);
    }

    /// <inheritdoc />
    public async Task DeleteByPrefixAsync(string prefix, int maxConcurrency = 25,
        CancellationToken cancellationToken = default)
    {
        using var semaphore = new SemaphoreSlim(maxConcurrency);
        var tasks = new List<Task>();

        await foreach (var blob in ListBlobsAsync(prefix, cancellationToken))
        {
            await semaphore.WaitAsync(cancellationToken);
            tasks.Add(Task.Run(async () =>
            {
                try
                {
                    await DeleteAsync(blob.Name, cancellationToken);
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
    public bool CanGenerateSasUri => _containerClient.CanGenerateSasUri;

    /// <inheritdoc />
    public Uri GetSasUri(
        string blobPath,
        TimeSpan? expiry = null,
        BlobSasPermissions permissions = BlobSasPermissions.Read,
        string? contentDispositionFilename = null,
        bool inline = false)
    {
        var blobClient = _containerClient.GetBlobClient(blobPath);

        var sasBuilder = BuildSasBuilder(
            blobPath, expiry, permissions, contentDispositionFilename, inline, blobClient.Uri);

        return blobClient.GenerateSasUri(sasBuilder);
    }

    /// <inheritdoc />
    public async Task<Uri> GetUserDelegationSasUriAsync(
        string blobPath,
        TimeSpan? expiry = null,
        BlobSasPermissions permissions = BlobSasPermissions.Read,
        string? contentDispositionFilename = null,
        bool inline = false,
        CancellationToken cancellationToken = default)
    {
        var blobClient = _containerClient.GetBlobClient(blobPath);

        var sasBuilder = BuildSasBuilder(
            blobPath, expiry, permissions, contentDispositionFilename, inline, blobClient.Uri);

        var delegationKey = await GetDelegationKeyAsync(cancellationToken);

        var queryParameters = sasBuilder.ToSasQueryParameters(
            delegationKey, _containerClient.AccountName);

        var uriBuilder = new UriBuilder(blobClient.Uri)
        {
            Query = queryParameters.ToString()
        };

        return uriBuilder.Uri;
    }

    /// <inheritdoc />
    public async Task<Uri> GetSasUriAsync(
        string blobPath,
        TimeSpan? expiry = null,
        BlobSasPermissions permissions = BlobSasPermissions.Read,
        string? contentDispositionFilename = null,
        bool inline = false,
        CancellationToken cancellationToken = default)
    {
        if (CanGenerateSasUri == true)
        {
            return GetSasUri(blobPath, expiry, permissions, contentDispositionFilename, inline);
        }

        return await GetUserDelegationSasUriAsync(
            blobPath, expiry, permissions, contentDispositionFilename, inline, cancellationToken);
    }

    /// <inheritdoc />
    public async Task SetHttpHeadersAsync(
        string blobPath,
        string? contentType = null,
        string? contentDisposition = null,
        CancellationToken cancellationToken = default)
    {
        var blobClient = _containerClient.GetBlobClient(blobPath);

        // SetHttpHeaders replaces the whole header set, so anything not supplied here
        // would be silently cleared. Read the current values and carry them forward.
        var existing = await blobClient.GetPropertiesAsync(cancellationToken: cancellationToken);

        var headers = new BlobHttpHeaders
        {
            ContentType = contentType ?? existing.Value.ContentType,
            ContentDisposition = contentDisposition ?? existing.Value.ContentDisposition,
            CacheControl = existing.Value.CacheControl,
            ContentEncoding = existing.Value.ContentEncoding,
            ContentLanguage = existing.Value.ContentLanguage,
            ContentHash = existing.Value.ContentHash
        };

        await blobClient.SetHttpHeadersAsync(headers, cancellationToken: cancellationToken);

        _logger.LogDebug(
            "Set http headers on blob {BlobPath} in container {Container}",
            blobPath, ContainerName);
    }

    /// <summary>
    /// Builds the SAS description shared by the service-SAS and user-delegation-SAS paths.
    /// </summary>
    /// <remarks>
    /// Response header overrides such as content-disposition are part of the signed string,
    /// so they must be set on the builder before the token is generated. Appending them to
    /// the query afterwards produces a URI whose signature does not match what the service
    /// computes, and the request fails authorization.
    /// </remarks>
    private BlobSasBuilder BuildSasBuilder(
        string blobPath,
        TimeSpan? expiry,
        BlobSasPermissions permissions,
        string? contentDispositionFilename,
        bool inline,
        Uri blobUri)
    {
        var now = DateTimeOffset.UtcNow;

        var sasBuilder = new BlobSasBuilder
        {
            BlobContainerName = ContainerName,
            BlobName = blobPath,
            Resource = "b",
            StartsOn = now.Subtract(ClockSkew),
            ExpiresOn = now.Add(expiry ?? TimeSpan.FromHours(1)),
            Protocol = string.Equals(blobUri.Scheme, "https", StringComparison.OrdinalIgnoreCase)
                ? SasProtocol.Https
                : SasProtocol.HttpsAndHttp
        };

        var disposition = BuildContentDisposition(contentDispositionFilename, inline);

        if (string.IsNullOrEmpty(disposition) == false)
        {
            sasBuilder.ContentDisposition = disposition;
        }

        sasBuilder.SetPermissions(permissions);

        return sasBuilder;
    }

    internal static string? BuildContentDisposition(string? filename, bool inline)
    {
        var hasFilename = string.IsNullOrWhiteSpace(filename) == false;

        if (hasFilename == false)
        {
            return inline == true ? "inline" : null;
        }

        var kind = inline == true ? "inline" : "attachment";

        return $"{kind}; filename=\"{filename}\"";
    }

    /// <summary>
    /// Returns a cached user-delegation key, requesting a new one when there is none or
    /// the cached key is close to expiring.
    /// </summary>
    private async Task<UserDelegationKey> GetDelegationKeyAsync(
        CancellationToken cancellationToken)
    {
        if (IsDelegationKeyUsable() == true)
        {
            return _delegationKey!;
        }

        await _delegationKeyLock.WaitAsync(cancellationToken);

        try
        {
            if (IsDelegationKeyUsable() == true)
            {
                return _delegationKey!;
            }

            var now = DateTimeOffset.UtcNow;
            var expiresOn = now.Add(DelegationKeyLifetime);

            var response = await _serviceClient.GetUserDelegationKeyAsync(
                now.Subtract(ClockSkew), expiresOn, cancellationToken);

            _delegationKey = response.Value;
            _delegationKeyExpiresOn = expiresOn;

            _logger.LogDebug(
                "Obtained a user delegation key valid until {ExpiresOn}", expiresOn);

            return _delegationKey;
        }
        finally
        {
            _delegationKeyLock.Release();
        }
    }

    private bool IsDelegationKeyUsable()
    {
        if (_delegationKey == null)
        {
            return false;
        }

        return _delegationKeyExpiresOn >
            DateTimeOffset.UtcNow.Add(DelegationKeyRefreshWindow);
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
