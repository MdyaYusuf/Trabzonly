using System.Linq.Expressions;
using Api.Core.Exceptions;
using Api.Core.Repositories;
using Api.Core.Responses;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Api.Features.Quizzes;

public class QuizService(
  IQuizRepository _quizRepository,
  IQuestionRepository _questionRepository,
  IUserQuizResultRepository _userQuizResultRepository,
  QuizMapper _mapper,
  QuizBusinessRules _businessRules,
  QuizCategoryBusinessRules _categoryBusinessRules,
  IUnitOfWork _unitOfWork,
  IMemoryCache _memoryCache,
  IValidator<CreateQuizRequest> _createValidator,
  IValidator<UpdateQuizRequest> _updateValidator,
  IValidator<SubmitQuizRequest> _submitValidator,
  IValidator<CheckQuizAnswerRequest> _checkAnswerValidator) : IQuizService
{
  private const string PlatformStatsCacheKey = "quizzes:platform-stats";
  private static readonly TimeSpan LeaderboardCacheDuration = TimeSpan.FromSeconds(60);
  public async Task<ReturnModel<List<QuizListItemDto>>> GetActiveListAsync(
    int? categoryId = null,
    string? sort = null,
    CancellationToken cancellationToken = default)
  {
    Expression<Func<Quiz, bool>> filter = categoryId.HasValue
      ? q => q.IsActive && q.QuizCategoryId == categoryId.Value
      : q => q.IsActive;

    List<QuizListItemDto> response = await _quizRepository.GetActiveListItemsAsync(
      filter,
      cancellationToken);

    return new ReturnModel<List<QuizListItemDto>>()
    {
      Success = true,
      Message = "Quiz listesi başarılı bir şekilde getirildi.",
      Data = response,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<QuizTakeDto>> GetTakeAsync(
    int id,
    CancellationToken cancellationToken = default)
  {
    Quiz quiz = await _businessRules.GetQuizIfExistAsync(
      id,
      include: query => query
        .Include(q => q.QuizCategory)
        .Include(q => q.Questions)
        .ThenInclude(q => q.Answers),
      enableTracking: false,
      cancellationToken: cancellationToken);

    _businessRules.QuizMustBeActive(quiz);

    QuizTakeDto response = _mapper.EntityToTakeDto(quiz);

    return new ReturnModel<QuizTakeDto>()
    {
      Success = true,
      Message = "Quiz çözme içeriği başarılı bir şekilde getirildi.",
      Data = response,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<QuizPlatformStatsDto>> GetPlatformStatsAsync(
    CancellationToken cancellationToken = default)
  {
    if (!_memoryCache.TryGetValue(PlatformStatsCacheKey, out QuizPlatformStatsDto? response) || response == null)
    {
      int totalQuizzes = await _quizRepository.Query(enableTracking: false)
        .CountAsync(q => q.IsActive, cancellationToken);

      List<QuizLeaderboardEntryDto> topEntries = await LoadLeaderboardEntriesAsync(
        take: 1,
        minDistinctQuizzes: QuizBusinessRules.MinDistinctQuizzesForLeaderboard,
        cancellationToken: cancellationToken);

      string? topUsername = topEntries.FirstOrDefault()?.Username;

      response = new QuizPlatformStatsDto(
        totalQuizzes,
        topUsername);

      _memoryCache.Set(PlatformStatsCacheKey, response, LeaderboardCacheDuration);
    }

    return new ReturnModel<QuizPlatformStatsDto>()
    {
      Success = true,
      Message = "Quiz platform istatistikleri başarılı bir şekilde getirildi.",
      Data = response,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<List<QuizLeaderboardEntryDto>>> GetLeaderboardAsync(
    int take = QuizBusinessRules.DefaultLeaderboardTake,
    CancellationToken cancellationToken = default)
  {
    if (take < 1)
    {
      take = QuizBusinessRules.DefaultLeaderboardTake;
    }

    if (take > QuizBusinessRules.DefaultLeaderboardTake)
    {
      take = QuizBusinessRules.DefaultLeaderboardTake;
    }

    string cacheKey = $"quizzes:leaderboard:{take}";

    if (!_memoryCache.TryGetValue(cacheKey, out List<QuizLeaderboardEntryDto>? response) || response == null)
    {
      response = await LoadLeaderboardEntriesAsync(
        take: take,
        minDistinctQuizzes: QuizBusinessRules.MinDistinctQuizzesForLeaderboard,
        cancellationToken: cancellationToken);

      _memoryCache.Set(cacheKey, response, LeaderboardCacheDuration);
    }

    return new ReturnModel<List<QuizLeaderboardEntryDto>>()
    {
      Success = true,
      Message = "Quiz liderlik tablosu başarılı bir şekilde getirildi.",
      Data = response,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<QuizUserStatsDto>> GetMyStatsAsync(
    Guid currentUserId,
    CancellationToken cancellationToken = default)
  {
    List<UserQuizResult> results = await _userQuizResultRepository.GetAllAsync(
      filter: r => r.UserId == currentUserId,
      enableTracking: false,
      cancellationToken: cancellationToken);

    if (results.Count == 0)
    {
      var empty = new QuizUserStatsDto(
        AverageScore: 0,
        AverageCompletionTime: TimeSpan.Zero,
        AttemptsCount: 0,
        DistinctQuizCount: 0);

      return new ReturnModel<QuizUserStatsDto>()
      {
        Success = true,
        Message = "Kullanıcı quiz istatistikleri başarılı bir şekilde getirildi.",
        Data = empty,
        StatusCode = 200
      };
    }

    double averageScore = Math.Round(results.Average(r => (double)r.Score), 2);
    TimeSpan averageCompletionTime = TimeSpan.FromTicks(
      (long)results.Average(r => r.CompletionTime.Ticks));
    int distinctQuizCount = results.Select(r => r.QuizId).Distinct().Count();

    var response = new QuizUserStatsDto(
      averageScore,
      averageCompletionTime,
      results.Count,
      distinctQuizCount);

    return new ReturnModel<QuizUserStatsDto>()
    {
      Success = true,
      Message = "Kullanıcı quiz istatistikleri başarılı bir şekilde getirildi.",
      Data = response,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<List<QuizResponseDto>>> GetAllAsync(
    Expression<Func<Quiz, bool>>? filter = null,
    Func<IQueryable<Quiz>, IQueryable<Quiz>>? include = null,
    Func<IQueryable<Quiz>, IOrderedQueryable<Quiz>>? orderBy = null,
    bool enableTracking = false,
    bool withDeleted = false,
    CancellationToken cancellationToken = default)
  {
    List<Quiz> quizzes = await _quizRepository.GetAllAsync(
      filter,
      include: include ?? (query => query
        .Include(q => q.QuizCategory)
        .Include(q => q.Questions)
        .ThenInclude(q => q.Answers)),
      orderBy: orderBy ?? (query => query.OrderBy(q => q.Title)),
      enableTracking,
      withDeleted,
      cancellationToken);

    List<QuizResponseDto> response = _mapper.EntityToResponseDtoList(quizzes);

    return new ReturnModel<List<QuizResponseDto>>()
    {
      Success = true,
      Message = "Quiz listesi başarılı bir şekilde getirildi.",
      Data = response,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<PagedResponse<QuizAdminListItemDto>>> GetAdminListAsync(
    QuizAdminListQueryRequest query,
    CancellationToken cancellationToken = default)
  {
    int pageNumber = query.PageNumber < 1 ? 1 : query.PageNumber;
    int pageSize = query.PageSize < 1 ? 10 : Math.Min(query.PageSize, 50);

    var (items, totalCount) = await _quizRepository.GetAdminListAsync(
      filter: BuildAdminListFilter(query),
      sort: query.Sort,
      pageNumber: pageNumber,
      pageSize: pageSize,
      cancellationToken: cancellationToken);

    var pagedResponse = new PagedResponse<QuizAdminListItemDto>(
      items,
      totalCount,
      pageNumber,
      pageSize);

    return new ReturnModel<PagedResponse<QuizAdminListItemDto>>()
    {
      Success = true,
      Message = "Quiz yönetim listesi başarılı bir şekilde getirildi.",
      Data = pagedResponse,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<QuizResponseDto>> GetByIdAsync(
    int id,
    Func<IQueryable<Quiz>, IQueryable<Quiz>>? include = null,
    bool enableTracking = false,
    CancellationToken cancellationToken = default)
  {
    Quiz quiz = await _businessRules.GetQuizIfExistAsync(
      id,
      include: include ?? (query => query
        .Include(q => q.QuizCategory)
        .Include(q => q.Questions)
        .ThenInclude(q => q.Answers)),
      enableTracking,
      cancellationToken);

    QuizResponseDto response = _mapper.EntityToResponseDto(quiz);

    return new ReturnModel<QuizResponseDto>()
    {
      Success = true,
      Message = "Quiz başarılı bir şekilde getirildi.",
      Data = response,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<List<QuizListItemDto>>> GetMostTakenQuizzesAsync(
    int count,
    CancellationToken cancellationToken = default)
  {
    List<QuizListItemDto> response = await _quizRepository.GetMostTakenListItemsAsync(
      count,
      cancellationToken);

    return new ReturnModel<List<QuizListItemDto>>()
    {
      Success = true,
      Message = "En çok çözülen quizler başarılı bir şekilde getirildi.",
      Data = response,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<CursorPagedResponse<QuizListItemDto>>> GetRecentQuizzesAsync(
    int count,
    DateTimeOffset? lastDateCursor = null,
    int? lastIdCursor = null,
    CancellationToken cancellationToken = default)
  {
    List<QuizListRow> rows = await _quizRepository.GetRecentListRowsAsync(
      count + 1,
      lastDateCursor,
      lastIdCursor,
      cancellationToken);

    bool hasNextPage = rows.Count > count;
    List<QuizListRow> rowsToReturn = hasNextPage ? rows.Take(count).ToList() : rows;
    QuizListRow? lastRow = rowsToReturn.LastOrDefault();

    var pagedResponse = new CursorPagedResponse<QuizListItemDto>
    {
      Items = rowsToReturn.Select(row => row.Item).ToList(),
      NextCursorDate = lastRow?.CreatedDate,
      NextCursorId = lastRow?.Item.Id.ToString(),
      HasNextPage = hasNextPage
    };

    return new ReturnModel<CursorPagedResponse<QuizListItemDto>>()
    {
      Success = true,
      Message = "En son eklenen quizler başarılı bir şekilde getirildi.",
      Data = pagedResponse,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<CreatedQuizResponseDto>> AddAsync(
    CreateQuizRequest request,
    string userRole,
    CancellationToken cancellationToken = default)
  {
    _businessRules.AdminRoleRequired(userRole);

    var validationResult = await _createValidator.ValidateAsync(request, cancellationToken);

    if (!validationResult.IsValid)
    {
      throw new ValidationException(validationResult.Errors);
    }

    await _businessRules.QuizTitleCannotBeDuplicatedAsync(request.Title, cancellationToken);
    await _categoryBusinessRules.CategoryMustExistAsync(request.QuizCategoryId, cancellationToken);
    _businessRules.QuestionsMustHaveExactlyOneCorrectAnswer(request.Questions);

    Quiz quiz = _mapper.CreateToEntity(request);

    await _quizRepository.AddAsync(quiz, cancellationToken);
    await _unitOfWork.SaveChangesAsync(cancellationToken);

    CreatedQuizResponseDto response = _mapper.EntityToCreatedResponseDto(quiz);

    return new ReturnModel<CreatedQuizResponseDto>()
    {
      Success = true,
      Message = "Quiz başarılı bir şekilde eklendi.",
      Data = response,
      StatusCode = 201
    };
  }

  public async Task<ReturnModel<NoData>> UpdateAsync(
    UpdateQuizRequest request,
    string userRole,
    CancellationToken cancellationToken = default)
  {
    _businessRules.AdminRoleRequired(userRole);

    var validationResult = await _updateValidator.ValidateAsync(request, cancellationToken);

    if (!validationResult.IsValid)
    {
      throw new ValidationException(validationResult.Errors);
    }

    await _businessRules.QuizTitleCannotBeDuplicatedWhenUpdatedAsync(request.Id, request.Title, cancellationToken);
    await _categoryBusinessRules.CategoryMustExistAsync(request.QuizCategoryId, cancellationToken);

    Quiz quiz = await _businessRules.GetQuizIfExistAsync(
      request.Id,
      include: query => query.Include(q => q.Questions).ThenInclude(q => q.Answers),
      enableTracking: true,
      cancellationToken: cancellationToken);

    _mapper.UpdateEntityFromRequest(request, quiz);

    if (request.Questions is not null)
    {
      _businessRules.QuestionsMustHaveExactlyOneCorrectAnswer(request.Questions);
      ReplaceQuizQuestions(quiz, request.Questions);
    }

    _quizRepository.Update(quiz);
    await _unitOfWork.SaveChangesAsync(cancellationToken);

    return new ReturnModel<NoData>()
    {
      Success = true,
      Message = "Quiz başarılı bir şekilde güncellendi.",
      StatusCode = 200
    };
  }

  private void ReplaceQuizQuestions(Quiz quiz, List<CreateQuestionRequest> questions)
  {
    if (quiz.Questions.Count > 0)
    {
      _questionRepository.DeleteRange(quiz.Questions.ToList());
      quiz.Questions.Clear();
    }

    foreach (CreateQuestionRequest questionRequest in questions.OrderBy(q => q.SortOrder))
    {
      var question = new Question
      {
        Text = questionRequest.Text,
        Explanation = questionRequest.Explanation,
        Points = questionRequest.Points,
        SortOrder = questionRequest.SortOrder
      };

      foreach (CreateAnswerRequest answerRequest in questionRequest.Answers)
      {
        question.Answers.Add(new Answer
        {
          Text = answerRequest.Text,
          IsCorrect = answerRequest.IsCorrect
        });
      }

      quiz.Questions.Add(question);
    }
  }

  public async Task<ReturnModel<NoData>> RemoveAsync(
    int id,
    string userRole,
    CancellationToken cancellationToken = default)
  {
    _businessRules.AdminRoleRequired(userRole);

    Quiz quiz = await _businessRules.GetQuizIfExistAsync(id, enableTracking: true, cancellationToken: cancellationToken);

    _quizRepository.Delete(quiz);
    await _unitOfWork.SaveChangesAsync(cancellationToken);

    return new ReturnModel<NoData>()
    {
      Success = true,
      Message = "Quiz başarılı bir şekilde silindi.",
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<CheckQuizAnswerResponse>> CheckAnswerAsync(
    CheckQuizAnswerRequest request,
    CancellationToken cancellationToken = default)
  {
    var validationResult = await _checkAnswerValidator.ValidateAsync(request, cancellationToken);

    if (!validationResult.IsValid)
    {
      throw new ValidationException(validationResult.Errors);
    }

    Quiz quiz = await _businessRules.GetQuizIfExistAsync(
      request.QuizId,
      include: query => query
        .Include(q => q.Questions.Where(question => question.Id == request.QuestionId))
        .ThenInclude(q => q.Answers),
      enableTracking: false,
      cancellationToken: cancellationToken);

    _businessRules.QuizMustBeActive(quiz);

    Question question = _businessRules.GetQuestionBelongingToQuizIfExist(quiz, request.QuestionId);
    Answer correctAnswer = _businessRules.GetCorrectAnswerIfExist(question);

    bool isCorrect = false;

    if (request.AnswerId.HasValue)
    {
      bool answerBelongsToQuestion = question.Answers.Any(a => a.Id == request.AnswerId.Value);

      if (!answerBelongsToQuestion)
      {
        throw new BusinessException("Gönderilen cevap bu soruya ait değil.");
      }

      isCorrect = request.AnswerId.Value == correctAnswer.Id;
    }

    var response = new CheckQuizAnswerResponse(
      isCorrect,
      correctAnswer.Id,
      question.Explanation);

    return new ReturnModel<CheckQuizAnswerResponse>()
    {
      Success = true,
      Message = "Cevap kontrolü başarılı bir şekilde tamamlandı.",
      Data = response,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<UserQuizResultResponseDto>> SubmitQuizAsync(
    SubmitQuizRequest request,
    Guid currentUserId,
    CancellationToken cancellationToken = default)
  {
    var validationResult = await _submitValidator.ValidateAsync(request, cancellationToken);

    if (!validationResult.IsValid)
    {
      throw new ValidationException(validationResult.Errors);
    }

    Quiz quiz = await _businessRules.GetQuizIfExistAsync(
      request.QuizId,
      include: query => query.Include(q => q.Questions).ThenInclude(q => q.Answers),
      enableTracking: false,
      cancellationToken: cancellationToken);

    _businessRules.QuizMustBeActive(quiz);
    _businessRules.SubmitAnswersMustBeValid(quiz, request.Answers);

    TimeSpan completionTime = _businessRules.ClampCompletionTime(
      request.CompletionTime,
      quiz.Questions.Count);

    int totalScore = 0;

    Dictionary<int, int> userAnswersDict = request.Answers
      .ToDictionary(a => a.QuestionId, a => a.AnswerId);

    foreach (Question question in quiz.Questions)
    {
      if (!userAnswersDict.TryGetValue(question.Id, out int submittedAnswerId))
      {
        continue;
      }

      Answer? correctAnswer = question.Answers.FirstOrDefault(a => a.IsCorrect);

      if (correctAnswer != null && correctAnswer.Id == submittedAnswerId)
      {
        totalScore += question.Points;
      }
    }

    var result = new UserQuizResult
    {
      QuizId = quiz.Id,
      UserId = currentUserId,
      Score = totalScore,
      CompletionTime = completionTime,
      CompletedAt = DateTimeOffset.UtcNow
    };

    await _userQuizResultRepository.AddAsync(result, cancellationToken);
    await _unitOfWork.SaveChangesAsync(cancellationToken);

    int maxScore = quiz.Questions.Sum(q => q.Points);

    var response = new UserQuizResultResponseDto(
      result.Id,
      result.QuizId,
      result.UserId,
      result.Score,
      maxScore,
      result.CompletionTime,
      result.CompletedAt
    );

    return new ReturnModel<UserQuizResultResponseDto>()
    {
      Success = true,
      Message = "Quiz sonucu başarıyla kaydedildi.",
      Data = response,
      StatusCode = 201
    };
  }

  private async Task<List<QuizLeaderboardEntryDto>> LoadLeaderboardEntriesAsync(
    int take,
    int minDistinctQuizzes,
    CancellationToken cancellationToken)
  {
    var rows = await _userQuizResultRepository
      .Query(enableTracking: false)
      .Select(r => new
      {
        r.UserId,
        r.QuizId,
        r.Score,
        r.CompletionTime
      })
      .ToListAsync(cancellationToken);

    var ranked = rows
      .GroupBy(r => r.UserId)
      .Select(g => new
      {
        UserId = g.Key,
        AverageScore = Math.Round(g.Average(r => (double)r.Score), 2),
        AverageCompletionTime = TimeSpan.FromTicks((long)g.Average(r => r.CompletionTime.Ticks)),
        DistinctQuizCount = g.Select(r => r.QuizId).Distinct().Count()
      })
      .Where(x => x.DistinctQuizCount >= minDistinctQuizzes)
      .OrderByDescending(x => x.AverageScore)
      .ThenBy(x => x.AverageCompletionTime)
      .Take(take)
      .ToList();

    if (ranked.Count == 0)
    {
      return [];
    }

    List<Guid> topUserIds = ranked.Select(x => x.UserId).ToList();

    var users = await _userQuizResultRepository
      .Query(enableTracking: false)
      .Where(r => topUserIds.Contains(r.UserId))
      .Select(r => new
      {
        r.UserId,
        r.User.Username,
        r.User.ProfileImageUrl
      })
      .Distinct()
      .ToDictionaryAsync(x => x.UserId, cancellationToken);

    return ranked
      .Select((x, index) =>
      {
        users.TryGetValue(x.UserId, out var user);

        return new QuizLeaderboardEntryDto(
          Rank: index + 1,
          Username: user?.Username ?? string.Empty,
          ProfileImageUrl: user?.ProfileImageUrl,
          AverageScore: x.AverageScore,
          AverageCompletionTime: x.AverageCompletionTime,
          DistinctQuizCount: x.DistinctQuizCount);
      })
      .ToList();
  }

  private static Expression<Func<Quiz, bool>> BuildAdminListFilter(
    QuizAdminListQueryRequest query)
  {
    string? search = query.Search?.Trim();
    bool? isActive = query.IsActive;
    int? quizCategoryId = query.QuizCategoryId;

    return quiz =>
      (!isActive.HasValue || quiz.IsActive == isActive.Value) &&
      (!quizCategoryId.HasValue || quiz.QuizCategoryId == quizCategoryId.Value) &&
      (string.IsNullOrEmpty(search) ||
       quiz.Title.Contains(search) ||
       (quiz.Description != null && quiz.Description.Contains(search)) ||
       quiz.QuizCategory.Name.Contains(search));
  }
}
