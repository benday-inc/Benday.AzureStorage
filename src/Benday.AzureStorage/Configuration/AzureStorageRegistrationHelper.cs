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
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Benday.AzureStorage.Configuration;

/// <summary>
/// Dependency injection extension methods for registering Benday Azure Storage services,
/// blob repositories, table repositories, and typed queue clients.
/// </summary>
public static class AzureStorageRegistrationHelper
{
    /// <summary>
    /// Registers AzureStorageConfig, BlobServiceClient, TableServiceClient,
    /// QueueClientFactory, and MimeTypeUtil as singletons.
    /// Reads configuration from the named section (default "AzureStorage").
    /// </summary>
    /// <param name="services">The service collection to add the registrations to.</param>
    /// <param name="configuration">The configuration root used to bind the storage settings.</param>
    /// <param name="sectionName">The configuration section name to bind. Defaults to "AzureStorage".</param>
    /// <returns>The same service collection, to allow chaining.</returns>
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
    /// <param name="services">The service collection to add the registration to.</param>
    /// <param name="containerName">The name of the blob container the repository targets.</param>
    /// <returns>The same service collection, to allow chaining.</returns>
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
    /// <typeparam name="TRepo">The concrete table repository type to register.</typeparam>
    /// <typeparam name="TEntity">The table entity type the repository manages.</typeparam>
    /// <param name="services">The service collection to add the registration to.</param>
    /// <returns>The same service collection, to allow chaining.</returns>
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
    /// <typeparam name="T">The message type sent and received through the queue.</typeparam>
    /// <param name="services">The service collection to add the registration to.</param>
    /// <param name="queueName">The name of the queue the client targets.</param>
    /// <param name="configure">An optional callback to customize the queue options.</param>
    /// <returns>The same service collection, to allow chaining.</returns>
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

    /// <summary>
    /// Register a queue listener that drives an <see cref="IQueueMessageHandler{T}"/> for each message
    /// on a queue, along with the supporting handler, listener options, and (unless already registered)
    /// the underlying <see cref="TypedQueueClient{T}"/>.
    /// </summary>
    /// <typeparam name="T">The message type received from the queue.</typeparam>
    /// <typeparam name="THandler">The handler that processes each received message.</typeparam>
    /// <param name="services">The service collection to add the registrations to.</param>
    /// <param name="queueName">The name of the queue the listener targets.</param>
    /// <param name="hostAsBackgroundService">
    /// When true (the default), the listener is also registered as a hosted service so the generic host
    /// runs its continuous polling loop. Set to false to register the listener without hosting it — for a
    /// one-shot, triggered pass you resolve <see cref="TypedQueueListener{T}"/> and call
    /// <see cref="TypedQueueListener{T}.RunOnceAsync"/> yourself (for example, an Azure Container Apps job).
    /// </param>
    /// <param name="configureListener">An optional callback to customize the listener polling, visibility, heartbeat, and drain settings.</param>
    /// <param name="configureQueue">
    /// An optional callback to customize the underlying queue options. Only applied when a
    /// <see cref="TypedQueueClient{T}"/> for this type has not already been registered.
    /// </param>
    /// <returns>The same service collection, to allow chaining.</returns>
    public static IServiceCollection AddQueueListener<T, THandler>(
        this IServiceCollection services,
        string queueName,
        bool hostAsBackgroundService = true,
        Action<TypedQueueListenerOptions>? configureListener = null,
        Action<TypedQueueOptions>? configureQueue = null)
        where T : class
        where THandler : class, IQueueMessageHandler<T>
    {
        var queueOptions = new TypedQueueOptions { QueueName = queueName };
        configureQueue?.Invoke(queueOptions);

        services.TryAddSingleton(new TypedQueueOptions<T>(queueOptions));
        services.TryAddSingleton<TypedQueueClient<T>>(sp =>
            new TypedQueueClient<T>(
                sp.GetRequiredService<QueueClientFactory>(),
                sp.GetRequiredService<TypedQueueOptions<T>>(),
                sp.GetRequiredService<ILogger<TypedQueueClient<T>>>()));

        var listenerOptions = new TypedQueueListenerOptions<T>();
        configureListener?.Invoke(listenerOptions);
        services.TryAddSingleton(listenerOptions);

        services.TryAddSingleton<IQueueMessageHandler<T>, THandler>();
        services.TryAddSingleton<TypedQueueListener<T>>();

        if (hostAsBackgroundService)
        {
            services.AddHostedService(sp => sp.GetRequiredService<TypedQueueListener<T>>());
        }

        return services;
    }
}
