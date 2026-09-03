using System.Collections.Concurrent;
using Azure.Identity;
using Azure.Storage.Queues;
using Benday.AzureStorage.Configuration;

namespace Benday.AzureStorage.Queues;

/// <summary>
/// Creates and caches <see cref="QueueClient"/> instances for Azure Storage queues.
/// Clients are built according to the supplied <see cref="AzureStorageConfig"/> (development
/// storage, <see cref="DefaultAzureCredential"/>, or connection string) and reused per queue name.
/// </summary>
public class QueueClientFactory
{
    private readonly AzureStorageConfig _config;
    private readonly ConcurrentDictionary<string, QueueClient> _clients = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="QueueClientFactory"/> class.
    /// </summary>
    /// <param name="config">Storage configuration that determines how queue clients are created.</param>
    public QueueClientFactory(AzureStorageConfig config)
    {
        _config = config;
    }

    /// <summary>
    /// Gets (or creates and caches) a <see cref="QueueClient"/> for the specified queue.
    /// When <paramref name="poisonQueue"/> is true, the client targets the corresponding
    /// poison queue (the queue name suffixed with "-poison"). If configured to create structures,
    /// the underlying queue is created if it does not already exist.
    /// </summary>
    /// <param name="queueName">The base name of the queue.</param>
    /// <param name="poisonQueue">When true, returns a client for the "-poison" variant of the queue.</param>
    /// <returns>A cached or newly created <see cref="QueueClient"/> for the effective queue name.</returns>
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
                var uri = new Uri($"{_config.GetQueueServiceUri().AbsoluteUri.TrimEnd('/')}/{name}");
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
