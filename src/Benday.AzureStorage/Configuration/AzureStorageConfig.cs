namespace Benday.AzureStorage.Configuration;

public class AzureStorageConfig
{
    public bool UseDevelopmentStorage { get; set; } = false;
    public string ConnectionString { get; set; } = string.Empty;
    public string AccountName { get; set; } = string.Empty;
    public bool UseDefaultAzureCredential { get; set; } = false;
    public bool CreateStructures { get; set; } = false;
}
