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
    }
}
