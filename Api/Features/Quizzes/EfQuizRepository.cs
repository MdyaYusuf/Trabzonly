using System.Linq.Expressions;
using Api.Core.Repositories;
using Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Quizzes;

public class EfQuizRepository : EfBaseRepository<BaseDbContext, Quiz, int>, IQuizRepository
{
  private static readonly Expression<Func<Quiz, QuizListRow>> ListRowSelector = quiz => new QuizListRow(
    new QuizListItemDto(
      quiz.Id,
      quiz.Title,
      quiz.Description,
      quiz.QuizCategory.Name,
      quiz.QuizCategory.ImageUrl,
      quiz.Questions.Count,
      quiz.UserQuizResults.Count,
      quiz.UserQuizResults.Any() && quiz.Questions.Sum(question => question.Points) > 0
        ? (double?)Math.Round(
          quiz.UserQuizResults.Average(result => (double)result.Score) * 100
            / quiz.Questions.Sum(question => question.Points),
          1)
        : null),
    quiz.CreatedDate);

  public EfQuizRepository(BaseDbContext context) : base(context)
  {

  }

  public async Task<(List<QuizAdminListItemDto> Items, int TotalCount)> GetAdminListAsync(
    Expression<Func<Quiz, bool>>? filter = null,
    string? sort = null,
    int pageNumber = 1,
    int pageSize = 10,
    CancellationToken cancellationToken = default)
  {
    IQueryable<Quiz> query = _context.Set<Quiz>().AsNoTracking();

    if (filter != null)
    {
      query = query.Where(filter);
    }

    int totalCount = await query.CountAsync(cancellationToken);

    query = ApplyAdminSort(query, sort);

    List<QuizAdminListItemDto> items = await query
      .Skip((pageNumber - 1) * pageSize)
      .Take(pageSize)
      .Select(quiz => new QuizAdminListItemDto(
        quiz.Id,
        quiz.Title,
        quiz.Description,
        quiz.QuizCategoryId,
        quiz.QuizCategory.Name,
        quiz.Questions.Count,
        quiz.IsActive))
      .ToListAsync(cancellationToken);

    return (items, totalCount);
  }

  public async Task<List<QuizListItemDto>> GetActiveListItemsAsync(
    Expression<Func<Quiz, bool>> filter,
    CancellationToken cancellationToken = default)
  {
    return await Query()
      .Where(filter)
      .OrderByDescending(quiz => quiz.UserQuizResults.Count)
      .ThenBy(quiz => quiz.Title)
      .Select(ListRowSelector)
      .Select(row => row.Item)
      .ToListAsync(cancellationToken);
  }

  public async Task<List<QuizListItemDto>> GetMostTakenListItemsAsync(
    int count,
    CancellationToken cancellationToken = default)
  {
    return await Query()
      .Where(quiz => quiz.IsActive)
      .OrderByDescending(quiz => quiz.UserQuizResults.Count)
      .Take(count)
      .Select(ListRowSelector)
      .Select(row => row.Item)
      .ToListAsync(cancellationToken);
  }

  public async Task<List<QuizListRow>> GetRecentListRowsAsync(
    int count,
    DateTimeOffset? lastDateCursor,
    int? lastIdCursor,
    CancellationToken cancellationToken = default)
  {
    IQueryable<Quiz> query = Query().Where(quiz => quiz.IsActive);

    if (lastDateCursor.HasValue && lastIdCursor.HasValue)
    {
      DateTimeOffset cursorDate = lastDateCursor.Value;
      int cursorId = lastIdCursor.Value;

      query = query.Where(quiz => quiz.CreatedDate < cursorDate ||
                                  (quiz.CreatedDate == cursorDate && quiz.Id < cursorId));
    }

    return await query
      .OrderByDescending(quiz => quiz.CreatedDate)
      .ThenByDescending(quiz => quiz.Id)
      .Take(count)
      .Select(ListRowSelector)
      .ToListAsync(cancellationToken);
  }

  private static IQueryable<Quiz> ApplyAdminSort(
    IQueryable<Quiz> query,
    string? sort)
  {
    string normalized = sort?.Trim().ToLowerInvariant() ?? QuizAdminSortOptions.TitleAsc;

    return normalized switch
    {
      QuizAdminSortOptions.QuestionsAsc => query
        .OrderBy(quiz => quiz.Questions.Count)
        .ThenBy(quiz => quiz.Title),
      QuizAdminSortOptions.QuestionsDesc => query
        .OrderByDescending(quiz => quiz.Questions.Count)
        .ThenBy(quiz => quiz.Title),
      _ => query
        .OrderBy(quiz => quiz.Title)
        .ThenBy(quiz => quiz.Id)
    };
  }
}
