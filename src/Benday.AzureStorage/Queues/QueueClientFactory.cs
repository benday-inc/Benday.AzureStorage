using System.Collections.Concurrent;
using Azure.Identity;
using Azure.Storage.Queues;
using Benday.AzureStorage.Configuration;

namespace Benday.AzureStorage.Queues;

public class QueueClientFactory
{
    private readonly AzureStorageConfig _config;
    private readonly ConcurrentDictionary<string, QueueClient> _clients = new();

    public QueueClientFactory(AzureStorageConfig config)
    {
        _config = config;
    }

    public virtual QueueClient GetClient(string queueName, bool poisonQueue = false)
    {
        var effectiveName = poisonQueue ? $"{queueName}-poison" : queueName;

        return _clients.GetOrAdd(effectiveName, name =>
        {
            QueueClient client;

            if (_config.UseDevelopmentStorage)
            {
                client = new QueueClient("UseDevelopmentStorage=true", name);
            }
            else if (_config.UseDefaultAzureCredential)
            {
                var uri = new Uri($"https://{_config.AccountName}.queue.core.windows.net/{name}");
                client = new QueueClient(uri, new DefaultAzureCredential());
            }
            else
            {
                client = new QueueClient(_config.ConnectionString, name);
            }

            if (_config.CreateStructures)
            {
                client.CreateIfNotExists();
            }

            return client;
        });
    }
}
