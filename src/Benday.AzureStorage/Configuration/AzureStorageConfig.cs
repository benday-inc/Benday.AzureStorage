namespace Benday.AzureStorage.Configuration;

/// <summary>
/// Configuration settings that control how the library connects to Azure Storage and
/// whether it provisions storage structures automatically.
/// </summary>
public class AzureStorageConfig
{
    /// <summary>
    /// Gets or sets a value indicating whether to connect to the local storage emulator
    /// using "UseDevelopmentStorage=true". When true, this takes precedence over the
    /// connection string and credential options.
    /// </summary>
    public bool UseDevelopmentStorage { get; set; } = false;

    /// <summary>
    /// Gets or sets the Azure Storage connection string used when neither development
    /// storage nor <see cref="UseDefaultAzureCredential"/> is enabled.
    /// </summary>
    public string ConnectionString { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the Azure Storage account name used to build service endpoints when
    /// connecting with <see cref="UseDefaultAzureCredential"/>.
    /// </summary>
    public string AccountName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether to authenticate using
    /// <see cref="Azure.Identity.DefaultAzureCredential"/> against endpoints derived from
    /// <see cref="AccountName"/>.
    /// </summary>
    public bool UseDefaultAzureCredential { get; set; } = false;

    /// <summary>
    /// Gets or sets a value indicating whether repositories should create their backing
    /// containers or tables automatically if they do not already exist.
    /// </summary>
    public bool CreateStructures { get; set; } = false;

    /// <summary>
    /// Gets or sets the DNS suffix used when building service endpoints from
    /// <see cref="AccountName"/>. Defaults to the Azure public cloud
    /// ("core.windows.net"). Set this for sovereign clouds such as
    /// "core.chinacloudapi.cn" or "core.usgovcloudapi.net".
    /// </summary>
    public string EndpointSuffix { get; set; } = "core.windows.net";

    /// <summary>
    /// Gets or sets an explicit blob service endpoint that overrides the URI derived from
    /// <see cref="AccountName"/> and <see cref="EndpointSuffix"/>. Required to point a
    /// token-credential client at a non-standard endpoint such as the Azurite emulator
    /// (for example "https://127.0.0.1:10000/devstoreaccount1"), which is the only way to
    /// exercise user-delegation SAS locally.
    /// </summary>
    public string BlobServiceUri { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets an explicit table service endpoint that overrides the URI derived from
    /// <see cref="AccountName"/> and <see cref="EndpointSuffix"/>.
    /// </summary>
    public string TableServiceUri { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets an explicit queue service endpoint that overrides the URI derived from
    /// <see cref="AccountName"/> and <see cref="EndpointSuffix"/>. Queue clients append the
    /// queue name to this endpoint.
    /// </summary>
    public string QueueServiceUri { get; set; } = string.Empty;

    /// <summary>
    /// Builds the blob service endpoint, preferring <see cref="BlobServiceUri"/> when set and
    /// otherwise deriving it from <see cref="AccountName"/> and <see cref="EndpointSuffix"/>.
    /// </summary>
    /// <returns>The blob service endpoint URI.</returns>
    public Uri GetBlobServiceUri() => BuildServiceUri(BlobServiceUri, "blob");

    /// <summary>
    /// Builds the table service endpoint, preferring <see cref="TableServiceUri"/> when set and
    /// otherwise deriving it from <see cref="AccountName"/> and <see cref="EndpointSuffix"/>.
    /// </summary>
    /// <returns>The table service endpoint URI.</returns>
    public Uri GetTableServiceUri() => BuildServiceUri(TableServiceUri, "table");

    /// <summary>
    /// Builds the queue service endpoint, preferring <see cref="QueueServiceUri"/> when set and
    /// otherwise deriving it from <see cref="AccountName"/> and <see cref="EndpointSuffix"/>.
    /// </summary>
    /// <returns>The queue service endpoint URI.</returns>
    public Uri GetQueueServiceUri() => BuildServiceUri(QueueServiceUri, "queue");

    private Uri BuildServiceUri(string explicitUri, string service)
    {
        if (string.IsNullOrWhiteSpace(explicitUri) == false)
        {
            return new Uri(explicitUri.TrimEnd('/'));
        }

        var suffix = string.IsNullOrWhiteSpace(EndpointSuffix) == true
            ? "core.windows.net"
            : EndpointSuffix.Trim().Trim('.');

        return new Uri($"https://{AccountName}.{service}.{suffix}");
    }
}
