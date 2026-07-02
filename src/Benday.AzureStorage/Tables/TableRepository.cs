using System.Linq.Expressions;
using Azure.Data.Tables;
using Benday.AzureStorage.Configuration;
using Benday.Common.Interfaces;
using Microsoft.Extensions.Logging;

namespace Benday.AzureStorage.Tables;

/// <summary>
/// Base class for Azure Table Storage repositories. Provides read, query, save, and delete
/// operations against a single table. Concrete subclasses supply the table name and,
/// optionally, override the default partition key.
/// </summary>
/// <typeparam name="T">The Azure Table Storage entity type managed by this repository.</typeparam>
public abstract class TableRepository<T>
    : ITableRepository<T>
    where T : class, ITableEntity, IEntityIdentity<string>, new()
{
    private readonly TableServiceClient _serviceClient;
    private readonly AzureStorageConfig _config;
    private readonly ILogger _logger;
    private TableClient? _tableClient;

    /// <summary>
    /// Initializes a new instance of the <see cref="TableRepository{T}"/> class.
    /// </summary>
    /// <param name="serviceClient">The Azure Table service client used to obtain table clients.</param>
    /// <param name="config">Azure Storage configuration controlling behavior such as automatic structure creation.</param>
    /// <param name="logger">The logger used for diagnostic messages.</param>
    protected TableRepository(
        TableServiceClient serviceClient,
        AzureStorageConfig config,
        ILogger logger)
    {
        _serviceClient = serviceClient;
        _config = config;
        _logger = logger;
    }

    /// <summary>
    /// Gets the name of the Azure Storage table that this repository operates against.
    /// </summary>
    protected abstract string TableName { get; }

    /// <summary>
    /// Gets the partition key used when a caller does not supply one. Defaults to "default".
    /// </summary>
    protected virtual string DefaultPartitionKey => "default";

    /// <summary>
    /// Gets a cached <see cref="TableClient"/> for <see cref="TableName"/>, creating the table
    /// first when <see cref="AzureStorageConfig.CreateStructures"/> is enabled.
    /// </summary>
    /// <returns>A table client bound to this repository's table.</returns>
    protected async Task<TableClient> GetTableClientAsync()
    {
        if (_tableClient != null)
        {
            return _tableClient;
        }

        _tableClient = _serviceClient.GetTableClient(TableName);

        if (_config.CreateStructures)
        {
            await _tableClient.CreateIfNotExistsAsync();
        }

        return _tableClient;
    }

    /// <inheritdoc />
    public async Task SaveAsync(T entity)
    {
        var client = await GetTableClientAsync();
        await client.UpsertEntityAsync(entity);
        _logger.LogDebug("Saved entity {RowKey} to table {TableName}", entity.RowKey, TableName);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(T entity)
    {
        var client = await GetTableClientAsync();
        await client.DeleteEntityAsync(entity.PartitionKey, entity.RowKey);
    }

    /// <inheritdoc />
    public async Task<T?> GetByIdAsync(string id)
    {
        return await GetByIdAsync(DefaultPartitionKey, id);
    }

    /// <inheritdoc />
    public async Task<IList<T>> GetAllAsync()
    {
        return await GetAllAsync(DefaultPartitionKey);
    }

    /// <inheritdoc />
    public async Task<T?> GetByIdAsync(string partitionKey, string rowKey)
    {
        var filter = $"PartitionKey eq '{partitionKey}' and RowKey eq '{rowKey}'";
        var client = await GetTableClientAsync();
        var results = new List<T>();

        await foreach (var entity in client.QueryAsync<T>(filter))
        {
            results.Add(entity);
        }

        return results.FirstOrDefault();
    }

    /// <inheritdoc />
    public async Task<IList<T>> GetAllAsync(string partitionKey)
    {
        var filter = $"PartitionKey eq '{partitionKey}'";
        var client = await GetTableClientAsync();
        var results = new List<T>();

        await foreach (var entity in client.QueryAsync<T>(filter))
        {
            results.Add(entity);
        }

        return results;
    }

    /// <inheritdoc />
    public async Task<IList<T>> QueryAsync(Expression<Func<T, bool>> filter)
    {
        var client = await GetTableClientAsync();
        var results = new List<T>();

        await foreach (var entity in client.QueryAsync(filter))
        {
            results.Add(entity);
        }

        return results;
    }

    /// <inheritdoc />
    public async Task DeleteAsync(string rowKey)
    {
        await DeleteAsync(DefaultPartitionKey, rowKey);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(string partitionKey, string rowKey)
    {
        var client = await GetTableClientAsync();
        await client.DeleteEntityAsync(partitionKey, rowKey);
    }

    /// <inheritdoc />
    public async Task InitializeTableAsync()
    {
        var client = await GetTableClientAsync();
        await client.CreateIfNotExistsAsync();
    }
}
