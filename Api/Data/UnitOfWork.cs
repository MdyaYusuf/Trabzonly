using Api.Core.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Api.Data;

public class UnitOfWork(BaseDbContext _context) : IUnitOfWork
{
  public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
  {
    return await _context.SaveChangesAsync(cancellationToken);
  }

  public async Task ExecuteInTransactionAsync(
    Func<CancellationToken, Task> action,
    CancellationToken cancellationToken = default)
  {
    if (_context.Database.CurrentTransaction != null)
    {
      await action(cancellationToken);
      return;
    }

    await using IDbContextTransaction transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
    await action(cancellationToken);
    await transaction.CommitAsync(cancellationToken);
  }

  public async Task<T> ExecuteInTransactionAsync<T>(
    Func<CancellationToken, Task<T>> action,
    CancellationToken cancellationToken = default)
  {
    if (_context.Database.CurrentTransaction != null)
    {
      return await action(cancellationToken);
    }

    await using IDbContextTransaction transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
    T result = await action(cancellationToken);
    await transaction.CommitAsync(cancellationToken);
    return result;
  }

  // Retries a transactional operation once when a concurrent request inserted the same unique row first.
  // The retry re-runs the whole operation, so existence checks inside it see the committed row.
  public async Task<T> ExecuteInTransactionWithUniqueRetryAsync<T>(
    Func<CancellationToken, Task<T>> action,
    CancellationToken cancellationToken = default)
  {
    // Inside an outer transaction the owner must roll back, so the operation can only run once here.
    if (_context.Database.CurrentTransaction != null)
    {
      return await action(cancellationToken);
    }

    try
    {
      return await ExecuteInTransactionAsync(action, cancellationToken);
    }
    catch (DbUpdateException exception) when (UniqueConstraintViolation.IsMatch(exception))
    {
      // The transaction has already rolled back. Detach the failed entries before retrying.
      _context.ChangeTracker.Clear();
    }

    return await ExecuteInTransactionAsync(action, cancellationToken);
  }

  public async ValueTask DisposeAsync()
  {
    await _context.DisposeAsync();
  }
}