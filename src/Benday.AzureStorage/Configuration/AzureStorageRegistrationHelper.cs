using Azure.Data.Tables;
using Azure.Identity;
using Azure.Storage.Blobs;
using Azure.Storage.Queues;
using Benday.AzureStorage.Blobs;
using Benday.AzureStorage.Queues;
using Benday.AzureStorage.Utilities;
using Benday.Common.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Benday.AzureStorage.Configuration;

public static class AzureStorageRegistrationHelper
{
    /// <summary>
    /// Registers AzureStorageConfig, BlobServiceClient, TableServiceClient,
    /// QueueClientFactory, and MimeTypeUtil as singletons.
    /// Reads configuration from the named section (default "AzureStorage").
    /// </summary>
    public static IServiceCollection AddBendayAzureStorage(
        this IServiceCollection services,
        IConfiguration configuration,
        string sectionName = "AzureStorage")
    {
        var config = new AzureStorageConfig();
        configuration.GetSection(sectionName).Bind(config);

        services.AddSingleton(config);

        if (config.UseDevelopmentStorage)
        {
            services.AddSingleton(new BlobServiceClient("UseDevelopmentStorage=true"));
            services.AddSingleton(new TableServiceClient("UseDevelopmentStorage=true"));
        }
        else if (config.UseDefaultAzureCredential)
        {
            var credential = new DefaultAzureCredential();
            var blobUri = new Uri($"https://{config.AccountName}.blob.core.windows.net");
            var tableUri = new Uri($"https://{config.AccountName}.table.core.windows.net");

            services.AddSingleton(new BlobServiceClient(blobUri, credential));
            services.AddSingleton(new TableServiceClient(tableUri, credential));
        }
        else
        {
            services.AddSingleton(new BlobServiceClient(config.ConnectionString));
            services.AddSingleton(new TableServiceClient(config.ConnectionString));
        }

        services.AddSingleton<QueueClientFactory>();
        services.AddSingleton<IMimeTypeUtil, MimeTypeUtil>();

        return services;
    }

    /// <summary>
    /// Register a BlobRepository scoped to a specific container name.
    /// Multiple containers can be registered by calling this multiple times.
    /// </summary>
    public static IServiceCollection AddBlobRepository(
        this IServiceCollection services,
        string containerName)
    {
        services.AddSingleton<IBlobRepository>(sp =>
            new BlobRepository(
                sp.GetRequiredService<BlobServiceClient>(),
                sp.GetRequiredService<AzureStorageConfig>(),
                sp.GetRequiredService<IMimeTypeUtil>(),
                sp.GetRequiredService<ILogger<BlobRepository>>(),
                containerName));

        return services;
    }

    /// <summary>
    /// Register a table repository implementation.
    /// </summary>
    public static IServiceCollection AddTableRepository<TRepo, TEntity>(
        this IServiceCollection services)
        where TRepo : Tables.TableRepository<TEntity>
        where TEntity : class, Azure.Data.Tables.ITableEntity, IEntityIdentity<string>, new()
    {
        services.AddSingleton<Tables.ITableRepository<TEntity>>(sp =>
            ActivatorUtilities.CreateInstance<TRepo>(sp));

        return services;
    }

    /// <summary>
    /// Register a typed queue client for a specific message type and queue name.
    /// </summary>
    public static IServiceCollection AddTypedQueue<T>(
        this IServiceCollection services,
        string queueName,
        Action<TypedQueueOptions>? configure = null)
        where T : class
    {
        var options = new TypedQueueOptions { QueueName = queueName };
        configure?.Invoke(options);

        var typedOptions = new TypedQueueOptions<T>(options);
        services.AddSingleton(typedOptions);

        services.AddSingleton<TypedQueueClient<T>>(sp =>
            new TypedQueueClient<T>(
                sp.GetRequiredService<QueueClientFactory>(),
                typedOptions,
                sp.GetRequiredService<ILogger<TypedQueueClient<T>>>()));

        return services;
    }
}
