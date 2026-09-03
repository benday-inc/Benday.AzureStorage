using Benday.AzureStorage.Configuration;
using Xunit;

namespace Benday.AzureStorage.UnitTests;

public class AzureStorageConfigTests
{
    [Fact]
    public void DefaultValues_AreCorrect()
    {
        var config = new AzureStorageConfig();

        Assert.False(config.UseDevelopmentStorage);
        Assert.Equal(string.Empty, config.ConnectionString);
        Assert.Equal(string.Empty, config.AccountName);
        Assert.False(config.UseDefaultAzureCredential);
        Assert.False(config.CreateStructures);
        Assert.Equal("core.windows.net", config.EndpointSuffix);
        Assert.Equal(string.Empty, config.BlobServiceUri);
        Assert.Equal(string.Empty, config.TableServiceUri);
        Assert.Equal(string.Empty, config.QueueServiceUri);
    }

    [Fact]
    public void ServiceUris_DeriveFromAccountName_ByDefault()
    {
        var config = new AzureStorageConfig { AccountName = "honestcheetah" };

        Assert.Equal(
            "https://honestcheetah.blob.core.windows.net/",
            config.GetBlobServiceUri().AbsoluteUri);

        Assert.Equal(
            "https://honestcheetah.table.core.windows.net/",
            config.GetTableServiceUri().AbsoluteUri);

        Assert.Equal(
            "https://honestcheetah.queue.core.windows.net/",
            config.GetQueueServiceUri().AbsoluteUri);
    }

    [Fact]
    public void ServiceUris_HonorEndpointSuffix_ForSovereignClouds()
    {
        var config = new AzureStorageConfig
        {
            AccountName = "honestcheetah",
            EndpointSuffix = "core.usgovcloudapi.net"
        };

        Assert.Equal(
            "https://honestcheetah.blob.core.usgovcloudapi.net/",
            config.GetBlobServiceUri().AbsoluteUri);
    }

    [Fact]
    public void ServiceUris_FallBackToPublicCloud_WhenSuffixIsBlank()
    {
        var config = new AzureStorageConfig
        {
            AccountName = "honestcheetah",
            EndpointSuffix = "   "
        };

        Assert.Equal(
            "https://honestcheetah.blob.core.windows.net/",
            config.GetBlobServiceUri().AbsoluteUri);
    }

    /// <summary>
    /// The emulator case. A token-credential client cannot reach Azurite unless the
    /// endpoint can be overridden, and Azurite is the only way to exercise
    /// user-delegation SAS locally.
    /// </summary>
    [Fact]
    public void ExplicitBlobServiceUri_OverridesTheDerivedEndpoint()
    {
        var config = new AzureStorageConfig
        {
            AccountName = "devstoreaccount1",
            BlobServiceUri = "https://127.0.0.1:10000/devstoreaccount1"
        };

        Assert.Equal(
            "https://127.0.0.1:10000/devstoreaccount1",
            config.GetBlobServiceUri().AbsoluteUri);
    }

    [Fact]
    public void ExplicitServiceUri_TrailingSlashIsTrimmed()
    {
        var config = new AzureStorageConfig
        {
            AccountName = "devstoreaccount1",
            QueueServiceUri = "https://127.0.0.1:10001/devstoreaccount1/"
        };

        Assert.Equal(
            "https://127.0.0.1:10001/devstoreaccount1",
            config.GetQueueServiceUri().AbsoluteUri);
    }
}
