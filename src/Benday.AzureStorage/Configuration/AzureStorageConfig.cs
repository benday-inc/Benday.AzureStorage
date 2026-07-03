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
}
