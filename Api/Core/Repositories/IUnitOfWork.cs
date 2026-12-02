namespace Api.Core.Repositories;

public interface IUnitOfWork : IAsyncDisposable
{
  Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
  Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken = default);
  Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken = default);
  Task<T> ExecuteInTransactionWithUniqueRetryAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken cancellationToken = default);
}