using System.Linq.Expressions;
using Azure.Data.Tables;
using Benday.AzureStorage.Configuration;
using Benday.Common.Interfaces;
using Microsoft.Extensions.Logging;

namespace Benday.AzureStorage.Tables;

public abstract class TableRepository<T>
    : ITableRepository<T>
    where T : class, ITableEntity, IEntityIdentity<string>, new()
{
    private readonly TableServiceClient _serviceClient;
    private readonly AzureStorageConfig _config;
    private readonly ILogger _logger;
    private TableClient? _tableClient;

    protected TableRepository(
        TableServiceClient serviceClient,
        AzureStorageConfig config,
        ILogger logger)
    {
        _serviceClient = serviceClient;
        _config = config;
        _logger = logger;
    }

    protected abstract string TableName { get; }
    protected virtual string DefaultPartitionKey => "default";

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

    public async Task SaveAsync(T entity)
    {
        var client = await GetTableClientAsync();
        await client.UpsertEntityAsync(entity);
        _logger.LogDebug("Saved entity {RowKey} to table {TableName}", entity.RowKey, TableName);
    }

    public async Task DeleteAsync(T entity)
    {
        var client = await GetTableClientAsync();
        await client.DeleteEntityAsync(entity.PartitionKey, entity.RowKey);
    }

    public async Task<T?> GetByIdAsync(string id)
    {
        return await GetByIdAsync(DefaultPartitionKey, id);
    }

    public async Task<IList<T>> GetAllAsync()
    {
        return await GetAllAsync(DefaultPartitionKey);
    }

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

    public async Task DeleteAsync(string rowKey)
    {
        await DeleteAsync(DefaultPartitionKey, rowKey);
    }

    public async Task DeleteAsync(string partitionKey, string rowKey)
    {
        var client = await GetTableClientAsync();
        await client.DeleteEntityAsync(partitionKey, rowKey);
    }

    public async Task InitializeTableAsync()
    {
        var client = await GetTableClientAsync();
        await client.CreateIfNotExistsAsync();
    }
}
