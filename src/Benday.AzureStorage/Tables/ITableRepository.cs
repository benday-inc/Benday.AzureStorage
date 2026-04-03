using System.Linq.Expressions;
using Azure.Data.Tables;
using Benday.Common.Interfaces;

namespace Benday.AzureStorage.Tables;

/// <summary>
/// Table-specific repository methods beyond the shared IAsyncReadableRepository.
/// </summary>
public interface ITableRepository<T>
    : IAsyncReadableRepository<T, string>
    where T : class, ITableEntity, IEntityIdentity<string>, new()
{
    Task<T?> GetByIdAsync(string partitionKey, string rowKey);
    Task<IList<T>> GetAllAsync(string partitionKey);
    Task<IList<T>> QueryAsync(Expression<Func<T, bool>> filter);
    Task DeleteAsync(string rowKey);
    Task DeleteAsync(string partitionKey, string rowKey);
    Task InitializeTableAsync();
}
