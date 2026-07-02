using System.Linq.Expressions;
using Azure.Data.Tables;
using Benday.Common.Interfaces;

namespace Benday.AzureStorage.Tables;

/// <summary>
/// Table-specific repository methods beyond the shared IAsyncReadableRepository.
/// </summary>
/// <typeparam name="T">The Azure Table Storage entity type managed by this repository.</typeparam>
public interface ITableRepository<T>
    : IAsyncReadableRepository<T, string>
    where T : class, ITableEntity, IEntityIdentity<string>, new()
{
    /// <summary>
    /// Gets the entity with the specified partition key and row key, or null if it does not exist.
    /// </summary>
    /// <param name="partitionKey">The partition key of the entity to retrieve.</param>
    /// <param name="rowKey">The row key of the entity to retrieve.</param>
    /// <returns>The matching entity, or null if no entity matches.</returns>
    Task<T?> GetByIdAsync(string partitionKey, string rowKey);

    /// <summary>
    /// Gets all entities within the specified partition.
    /// </summary>
    /// <param name="partitionKey">The partition key whose entities should be returned.</param>
    /// <returns>A list of all entities in the partition.</returns>
    Task<IList<T>> GetAllAsync(string partitionKey);

    /// <summary>
    /// Gets all entities matching the supplied filter expression.
    /// </summary>
    /// <param name="filter">A LINQ expression used to filter the entities.</param>
    /// <returns>A list of entities that satisfy the filter.</returns>
    Task<IList<T>> QueryAsync(Expression<Func<T, bool>> filter);

    /// <summary>
    /// Deletes the entity with the specified row key from the default partition.
    /// </summary>
    /// <param name="rowKey">The row key of the entity to delete.</param>
    /// <returns>A task that completes when the entity has been deleted.</returns>
    Task DeleteAsync(string rowKey);

    /// <summary>
    /// Deletes the entity with the specified partition key and row key.
    /// </summary>
    /// <param name="partitionKey">The partition key of the entity to delete.</param>
    /// <param name="rowKey">The row key of the entity to delete.</param>
    /// <returns>A task that completes when the entity has been deleted.</returns>
    Task DeleteAsync(string partitionKey, string rowKey);

    /// <summary>
    /// Creates the backing table if it does not already exist.
    /// </summary>
    /// <returns>A task that completes when the table has been ensured to exist.</returns>
    Task InitializeTableAsync();
}
