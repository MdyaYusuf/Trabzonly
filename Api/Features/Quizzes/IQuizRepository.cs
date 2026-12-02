using System.Linq.Expressions;
using Api.Core.Repositories;

namespace Api.Features.Quizzes;

public record QuizListRow(QuizListItemDto Item, DateTimeOffset CreatedDate);

public interface IQuizRepository : IRepository<Quiz, int>
{
  Task<(List<QuizAdminListItemDto> Items, int TotalCount)> GetAdminListAsync(
    Expression<Func<Quiz, bool>>? filter = null,
    string? sort = null,
    int pageNumber = 1,
    int pageSize = 10,
    CancellationToken cancellationToken = default);

  Task<List<QuizListItemDto>> GetActiveListItemsAsync(
    Expression<Func<Quiz, bool>> filter,
    CancellationToken cancellationToken = default);

  Task<List<QuizListItemDto>> GetMostTakenListItemsAsync(
    int count,
    CancellationToken cancellationToken = default);

  Task<List<QuizListRow>> GetRecentListRowsAsync(
    int count,
    DateTimeOffset? lastDateCursor,
    int? lastIdCursor,
    CancellationToken cancellationToken = default);
}
