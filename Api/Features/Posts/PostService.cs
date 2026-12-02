using System.Linq.Expressions;
using Api.Core.Exceptions;
using Api.Core.Repositories;
using Api.Core.Responses;
using Api.Features.Polls;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Api.Features.Posts;

public class PostService(
  IPostRepository _postRepository,
  IPostReactionRepository _postReactionRepository,
  PostMapper _mapper,
  PostBusinessRules _businessRules,
  IUnitOfWork _unitOfWork,
  IMemoryCache _memoryCache,
  IValidator<CreatePostRequest> _createValidator,
  IValidator<UpdatePostRequest> _updateValidator) : IPostService
{
  private const string PlatformStatsCacheKey = "posts:platform-stats";
  private static readonly TimeSpan PlatformStatsCacheDuration = TimeSpan.FromSeconds(60);
  public async Task<ReturnModel<PagedResponse<PostResponseDto>>> GetAllAsync(
    Expression<Func<Post, bool>>? filter = null,
    Func<IQueryable<Post>, IQueryable<Post>>? include = null,
    Func<IQueryable<Post>, IOrderedQueryable<Post>>? orderBy = null,
    int pageNumber = 1,
    int pageSize = 10,
    bool enableTracking = false,
    bool withDeleted = false,
    Guid? currentUserId = null,
    CancellationToken cancellationToken = default)
  {
    IQueryable<Post> query = _postRepository.Query(enableTracking, withDeleted);

    if (filter != null)
    {
      query = query.Where(filter);
    }

    if (include != null)
    {
      query = include(query);
    }

    if (orderBy != null)
    {
      query = orderBy(query);
    }

    int totalCount = await query.CountAsync(cancellationToken);
    Guid? viewerId = currentUserId;

    List<PostResponseDto> responseDtos = await query
      .Skip((pageNumber - 1) * pageSize)
      .Take(pageSize)
      .Select(p => new PostResponseDto
      {
        Id = p.Id,
        Title = p.Title,
        Description = p.Description,
        Content = p.Content,
        IsActive = p.IsActive,
        LikeCount = p.LikeCount,
        DislikeCount = p.DislikeCount,
        CommentCount = p.CommentCount,
        CreatedDate = p.CreatedDate,
        UserId = p.UserId,
        AuthorUsername = p.User.Username,
        AuthorDisplayTag = p.User.DisplayTag,
        AuthorProfileImageUrl = p.User.ProfileImageUrl,
        CategoryId = p.CategoryId,
        CategoryName = p.Category.Name,
        Poll = p.Polls
          .Where(poll => poll.IsActive)
          .Select(poll => new PostPollSummaryDto
          {
            Id = poll.Id,
            Question = poll.Question,
            TotalVotes = poll.Options.Sum(option => option.VoteCount),
            Options = poll.Options
              .OrderBy(option => option.SortOrder)
              .ThenBy(option => option.Id)
              .Select(option => new PostPollOptionSummaryDto
              {
                Id = option.Id,
                Label = option.Label,
                SortOrder = option.SortOrder,
                VoteCount = option.VoteCount
              })
              .ToList()
          })
          .FirstOrDefault(),
        TopComment = p.Comments
          .Where(comment => comment.ParentCommentId == null && comment.IsApproved)
          .OrderByDescending(comment => comment.LikeCount)
          .ThenByDescending(comment => comment.CreatedDate)
          .Select(comment => new PostTopCommentDto
          {
            Id = comment.Id,
            Content = comment.Content,
            AuthorUsername = comment.User.Username,
            AuthorDisplayTag = comment.User.DisplayTag,
            LikeCount = comment.LikeCount,
            DislikeCount = comment.DislikeCount
          })
          .FirstOrDefault(),
        IsAuthorFollowedByCurrentUser = viewerId.HasValue &&
          p.User.Followers.Any(follow => follow.FollowerId == viewerId.Value),
        CurrentReaction = viewerId.HasValue
          ? p.Reactions
              .Where(reaction => reaction.UserId == viewerId.Value)
              .Select(reaction => (PostReactionType?)reaction.Type)
              .FirstOrDefault()
          : null
      })
      .ToListAsync(cancellationToken);

    var pagedResponse = new PagedResponse<PostResponseDto>(responseDtos, totalCount, pageNumber, pageSize);

    return new ReturnModel<PagedResponse<PostResponseDto>>()
    {
      Success = true,
      Message = "Post listesi başarılı bir şekilde getirildi.",
      Data = pagedResponse,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<PagedResponse<PostResponseDto>>> GetListAsync(
    PostListQueryRequest query,
    Guid? currentUserId = null,
    CancellationToken cancellationToken = default)
  {
    int pageNumber = query.PageNumber < 1 ? 1 : query.PageNumber;
    int pageSize = query.PageSize < 1 ? 10 : Math.Min(query.PageSize, 50);

    return await GetAllAsync(
      filter: BuildListFilter(query),
      orderBy: BuildListOrderBy(query.Sort),
      pageNumber: pageNumber,
      pageSize: pageSize,
      currentUserId: currentUserId,
      cancellationToken: cancellationToken);
  }

  public async Task<ReturnModel<PostResponseDto>> GetAsync(
    Expression<Func<Post, bool>> predicate,
    Func<IQueryable<Post>, IQueryable<Post>>? include = null,
    bool enableTracking = false,
    CancellationToken cancellationToken = default)
  {
    IQueryable<Post> query = _postRepository.Query(enableTracking);

    if (include != null)
    {
      query = include(query);
    }

    PostResponseDto? response = await query
      .Where(predicate)
      .Select(p => new PostResponseDto
      {
        Id = p.Id,
        Title = p.Title,
        Description = p.Description,
        Content = p.Content,
        IsActive = p.IsActive,
        LikeCount = p.LikeCount,
        DislikeCount = p.DislikeCount,
        CommentCount = p.CommentCount,
        CreatedDate = p.CreatedDate,
        UserId = p.UserId,
        AuthorUsername = p.User.Username,
        AuthorDisplayTag = p.User.DisplayTag,
        AuthorProfileImageUrl = p.User.ProfileImageUrl,
        CategoryId = p.CategoryId,
        CategoryName = p.Category.Name,
        Poll = p.Polls
          .Where(poll => poll.IsActive)
          .Select(poll => new PostPollSummaryDto
          {
            Id = poll.Id,
            Question = poll.Question,
            TotalVotes = poll.Options.Sum(option => option.VoteCount),
            Options = poll.Options
              .OrderBy(option => option.SortOrder)
              .ThenBy(option => option.Id)
              .Select(option => new PostPollOptionSummaryDto
              {
                Id = option.Id,
                Label = option.Label,
                SortOrder = option.SortOrder,
                VoteCount = option.VoteCount
              })
              .ToList()
          })
          .FirstOrDefault(),
        TopComment = p.Comments
          .Where(comment => comment.ParentCommentId == null && comment.IsApproved)
          .OrderByDescending(comment => comment.LikeCount)
          .ThenByDescending(comment => comment.CreatedDate)
          .Select(comment => new PostTopCommentDto
          {
            Id = comment.Id,
            Content = comment.Content,
            AuthorUsername = comment.User.Username,
            AuthorDisplayTag = comment.User.DisplayTag,
            LikeCount = comment.LikeCount,
            DislikeCount = comment.DislikeCount
          })
          .FirstOrDefault()
      })
      .FirstOrDefaultAsync(cancellationToken);

    if (response == null)
    {
      return new ReturnModel<PostResponseDto>()
      {
        Success = true,
        Message = "Eşleşen post bulunamadı.",
        Data = null,
        StatusCode = 200
      };
    }

    return new ReturnModel<PostResponseDto>()
    {
      Success = true,
      Message = "Post başarılı bir şekilde getirildi.",
      Data = response,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<PostResponseDto>> GetByIdAsync(
    Guid id,
    Func<IQueryable<Post>, IQueryable<Post>>? include = null,
    bool enableTracking = false,
    Guid? currentUserId = null,
    CancellationToken cancellationToken = default)
  {
    IQueryable<Post> query = _postRepository.Query(enableTracking);

    if (include != null)
    {
      query = include(query);
    }

    Guid? viewerId = currentUserId;

    PostResponseDto? response = await query
      .Where(p => p.Id == id)
      .Select(p => new PostResponseDto
      {
        Id = p.Id,
        Title = p.Title,
        Description = p.Description,
        Content = p.Content,
        IsActive = p.IsActive,
        LikeCount = p.LikeCount,
        DislikeCount = p.DislikeCount,
        CommentCount = p.CommentCount,
        CreatedDate = p.CreatedDate,
        UserId = p.UserId,
        AuthorUsername = p.User.Username,
        AuthorDisplayTag = p.User.DisplayTag,
        AuthorProfileImageUrl = p.User.ProfileImageUrl,
        CategoryId = p.CategoryId,
        CategoryName = p.Category.Name,
        Poll = p.Polls
          .Where(poll => poll.IsActive)
          .Select(poll => new PostPollSummaryDto
          {
            Id = poll.Id,
            Question = poll.Question,
            TotalVotes = poll.Options.Sum(option => option.VoteCount),
            Options = poll.Options
              .OrderBy(option => option.SortOrder)
              .ThenBy(option => option.Id)
              .Select(option => new PostPollOptionSummaryDto
              {
                Id = option.Id,
                Label = option.Label,
                SortOrder = option.SortOrder,
                VoteCount = option.VoteCount
              })
              .ToList()
          })
          .FirstOrDefault(),
        TopComment = p.Comments
          .Where(comment => comment.ParentCommentId == null && comment.IsApproved)
          .OrderByDescending(comment => comment.LikeCount)
          .ThenByDescending(comment => comment.CreatedDate)
          .Select(comment => new PostTopCommentDto
          {
            Id = comment.Id,
            Content = comment.Content,
            AuthorUsername = comment.User.Username,
            AuthorDisplayTag = comment.User.DisplayTag,
            LikeCount = comment.LikeCount,
            DislikeCount = comment.DislikeCount
          })
          .FirstOrDefault(),
        IsAuthorFollowedByCurrentUser = viewerId.HasValue &&
          p.User.Followers.Any(follow => follow.FollowerId == viewerId.Value),
        CurrentReaction = viewerId.HasValue
          ? p.Reactions
              .Where(reaction => reaction.UserId == viewerId.Value)
              .Select(reaction => (PostReactionType?)reaction.Type)
              .FirstOrDefault()
          : null
      })
      .FirstOrDefaultAsync(cancellationToken);

    if (response == null)
    {
      throw new NotFoundException($"{id} numaralı post bulunamadı.");
    }

    return new ReturnModel<PostResponseDto>()
    {
      Success = true,
      Message = "Post başarılı bir şekilde getirildi.",
      Data = response,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<List<PostResponseDto>>> GetTopCommentedPostsAsync(
    int count,
    Func<IQueryable<Post>, IQueryable<Post>>? include = null,
    bool enableTracking = false,
    bool withDeleted = false,
    CancellationToken cancellationToken = default)
  {
    bool canCache = include == null && !enableTracking && !withDeleted;
    string cacheKey = $"posts:top-commented:{count}";

    if (canCache && _memoryCache.TryGetValue(cacheKey, out List<PostResponseDto>? cached) && cached != null)
    {
      return new ReturnModel<List<PostResponseDto>>()
      {
        Success = true,
        Message = "En çok yorum alan postlar başarılı bir şekilde getirildi.",
        Data = cached,
        StatusCode = 200
      };
    }

    IQueryable<Post> query = _postRepository.Query(enableTracking, withDeleted)
      .Where(p => p.IsActive);

    if (include != null)
    {
      query = include(query);
    }

    List<PostResponseDto> response = await query
      .OrderByDescending(p => p.CommentCount)
      .Take(count)
      .Select(p => new PostResponseDto
      {
        Id = p.Id,
        Title = p.Title,
        Description = p.Description,
        Content = p.Content,
        IsActive = p.IsActive,
        LikeCount = p.LikeCount,
        DislikeCount = p.DislikeCount,
        CommentCount = p.CommentCount,
        CreatedDate = p.CreatedDate,
        UserId = p.UserId,
        AuthorUsername = p.User.Username,
        AuthorDisplayTag = p.User.DisplayTag,
        AuthorProfileImageUrl = p.User.ProfileImageUrl,
        CategoryId = p.CategoryId,
        CategoryName = p.Category.Name,
        Poll = p.Polls
          .Where(poll => poll.IsActive)
          .Select(poll => new PostPollSummaryDto
          {
            Id = poll.Id,
            Question = poll.Question,
            TotalVotes = poll.Options.Sum(option => option.VoteCount),
            Options = poll.Options
              .OrderBy(option => option.SortOrder)
              .ThenBy(option => option.Id)
              .Select(option => new PostPollOptionSummaryDto
              {
                Id = option.Id,
                Label = option.Label,
                SortOrder = option.SortOrder,
                VoteCount = option.VoteCount
              })
              .ToList()
          })
          .FirstOrDefault(),
        TopComment = p.Comments
          .Where(comment => comment.ParentCommentId == null && comment.IsApproved)
          .OrderByDescending(comment => comment.LikeCount)
          .ThenByDescending(comment => comment.CreatedDate)
          .Select(comment => new PostTopCommentDto
          {
            Id = comment.Id,
            Content = comment.Content,
            AuthorUsername = comment.User.Username,
            AuthorDisplayTag = comment.User.DisplayTag,
            LikeCount = comment.LikeCount,
            DislikeCount = comment.DislikeCount
          })
          .FirstOrDefault()
      })
      .ToListAsync(cancellationToken);

    if (canCache)
    {
      _memoryCache.Set(cacheKey, response, PlatformStatsCacheDuration);
    }

    return new ReturnModel<List<PostResponseDto>>()
    {
      Success = true,
      Message = "En çok yorum alan postlar başarılı bir şekilde getirildi.",
      Data = response,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<List<PostPreviewDto>>> GetMostEngagedPostsAsync(
    int count,
    CancellationToken cancellationToken = default)
  {
    int take = count < 1 ? 1 : count;
    string cacheKey = $"posts:most-engaged:{take}";

    if (!_memoryCache.TryGetValue(cacheKey, out List<PostPreviewDto>? response) || response == null)
    {
      response = await _postRepository.Query(enableTracking: false)
        .Where(p => p.IsActive)
        .OrderByDescending(p => p.LikeCount + p.CommentCount)
        .ThenByDescending(p => p.CreatedDate)
        .ThenByDescending(p => p.Id)
        .Take(take)
        .Select(p => new PostPreviewDto
        {
          Id = p.Id,
          Title = p.Title,
          Description = p.Description,
          AuthorUsername = p.User.Username,
          CategoryName = p.Category.Name,
          CreatedDate = p.CreatedDate,
          LikeCount = p.LikeCount,
          DislikeCount = p.DislikeCount,
          CommentCount = p.CommentCount
        })
        .ToListAsync(cancellationToken);

      _memoryCache.Set(cacheKey, response, PlatformStatsCacheDuration);
    }

    return new ReturnModel<List<PostPreviewDto>>()
    {
      Success = true,
      Message = "En çok etkileşim alan postlar başarılı bir şekilde getirildi.",
      Data = response,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<PostPlatformStatsDto>> GetPlatformStatsAsync(
    CancellationToken cancellationToken = default)
  {
    if (!_memoryCache.TryGetValue(PlatformStatsCacheKey, out PostPlatformStatsDto? response) || response == null)
    {
      PostPlatformStatsDto? aggregated = await _postRepository.Query(enableTracking: false)
        .Where(p => p.IsActive)
        .GroupBy(_ => 1)
        .Select(g => new PostPlatformStatsDto(
          g.Count(),
          g.Sum(p => p.CommentCount),
          g.Sum(p => p.LikeCount),
          g.Sum(p => p.DislikeCount)))
        .FirstOrDefaultAsync(cancellationToken);

      response = aggregated ?? new PostPlatformStatsDto(0, 0, 0, 0);
      _memoryCache.Set(PlatformStatsCacheKey, response, PlatformStatsCacheDuration);
    }

    return new ReturnModel<PostPlatformStatsDto>()
    {
      Success = true,
      Message = "Gönderi platform istatistikleri başarılı bir şekilde getirildi.",
      Data = response,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<CursorPagedResponse<PostResponseDto>>> GetRecentPostsAsync(
    int count,
    DateTimeOffset? lastDateCursor = null,
    Guid? lastIdCursor = null,
    Func<IQueryable<Post>, IQueryable<Post>>? include = null,
    bool enableTracking = false,
    bool withDeleted = false,
    CancellationToken cancellationToken = default)
  {
    IQueryable<Post> query = _postRepository.Query(enableTracking, withDeleted)
      .Where(p => p.IsActive);

    if (lastDateCursor.HasValue && lastIdCursor.HasValue)
    {
      DateTimeOffset cursorDate = lastDateCursor.Value;
      Guid cursorId = lastIdCursor.Value;

      query = query.Where(p =>
        p.CreatedDate < cursorDate ||
        (p.CreatedDate == cursorDate && p.Id.CompareTo(cursorId) < 0));
    }

    if (include != null)
    {
      query = include(query);
    }

    List<PostResponseDto> posts = await query
      .OrderByDescending(p => p.CreatedDate)
      .ThenByDescending(p => p.Id)
      .Take(count + 1)
      .Select(p => new PostResponseDto
      {
        Id = p.Id,
        Title = p.Title,
        Description = p.Description,
        Content = p.Content,
        IsActive = p.IsActive,
        LikeCount = p.LikeCount,
        DislikeCount = p.DislikeCount,
        CommentCount = p.CommentCount,
        CreatedDate = p.CreatedDate,
        UserId = p.UserId,
        AuthorUsername = p.User.Username,
        AuthorDisplayTag = p.User.DisplayTag,
        AuthorProfileImageUrl = p.User.ProfileImageUrl,
        CategoryId = p.CategoryId,
        CategoryName = p.Category.Name,
        Poll = p.Polls
          .Where(poll => poll.IsActive)
          .Select(poll => new PostPollSummaryDto
          {
            Id = poll.Id,
            Question = poll.Question,
            TotalVotes = poll.Options.Sum(option => option.VoteCount),
            Options = poll.Options
              .OrderBy(option => option.SortOrder)
              .ThenBy(option => option.Id)
              .Select(option => new PostPollOptionSummaryDto
              {
                Id = option.Id,
                Label = option.Label,
                SortOrder = option.SortOrder,
                VoteCount = option.VoteCount
              })
              .ToList()
          })
          .FirstOrDefault(),
        TopComment = p.Comments
          .Where(comment => comment.ParentCommentId == null && comment.IsApproved)
          .OrderByDescending(comment => comment.LikeCount)
          .ThenByDescending(comment => comment.CreatedDate)
          .Select(comment => new PostTopCommentDto
          {
            Id = comment.Id,
            Content = comment.Content,
            AuthorUsername = comment.User.Username,
            AuthorDisplayTag = comment.User.DisplayTag,
            LikeCount = comment.LikeCount,
            DislikeCount = comment.DislikeCount
          })
          .FirstOrDefault()
      })
      .ToListAsync(cancellationToken);

    bool hasNextPage = posts.Count > count;
    List<PostResponseDto> itemsToReturn = hasNextPage ? posts.Take(count).ToList() : posts;

    var pagedResponse = new CursorPagedResponse<PostResponseDto>
    {
      Items = itemsToReturn,
      NextCursorDate = itemsToReturn.LastOrDefault()?.CreatedDate,
      NextCursorId = itemsToReturn.LastOrDefault()?.Id.ToString(),
      HasNextPage = hasNextPage
    };

    return new ReturnModel<CursorPagedResponse<PostResponseDto>>()
    {
      Success = true,
      Message = "En son eklenen postlar başarılı bir şekilde getirildi.",
      Data = pagedResponse,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<CreatedPostResponseDto>> AddAsync(
    CreatePostRequest request,
    Guid currentUserId,
    string userRole,
    CancellationToken cancellationToken = default)
  {
    var validationResult = await _createValidator.ValidateAsync(request, cancellationToken);

    if (!validationResult.IsValid)
    {
      throw new ValidationException(validationResult.Errors);
    }

    await _businessRules.UserCannotExceedDailyPostLimitAsync(currentUserId, userRole, cancellationToken);
    await _businessRules.UserMustWaitBetweenPostsAsync(currentUserId, userRole, cancellationToken);
    await _businessRules.PostTitleMustBeUniqueAsync(request.Title, cancellationToken);

    Post post = _mapper.CreateToEntity(request);
    post.UserId = currentUserId;

    if (request.Poll != null)
    {
      AttachPollToPost(post, request.Poll);
    }

    await _postRepository.AddAsync(post, cancellationToken);
    await _unitOfWork.SaveChangesAsync(cancellationToken);

    CreatedPostResponseDto response = _mapper.EntityToCreatedResponseDto(post);

    return new ReturnModel<CreatedPostResponseDto>()
    {
      Success = true,
      Message = "Post başarılı bir şekilde eklendi.",
      Data = response,
      StatusCode = 201
    };
  }

  public async Task<ReturnModel<NoData>> UpdateAsync(
    UpdatePostRequest request,
    Guid currentUserId,
    string userRole,
    CancellationToken cancellationToken = default)
  {
    var validationResult = await _updateValidator.ValidateAsync(request, cancellationToken);

    if (!validationResult.IsValid)
    {
      throw new ValidationException(validationResult.Errors);
    }

    await _businessRules.PostTitleCannotBeDuplicatedWhenUpdated(request.Id, request.Title, cancellationToken);

    Post post = await _businessRules.GetPostIfExistAsync(
      request.Id,
      include: query => query.Include(p => p.Polls),
      enableTracking: true,
      cancellationToken: cancellationToken);

    _businessRules.UserMustBeOwnerOrAdmin(post.UserId, currentUserId, userRole);

    _mapper.UpdateEntityFromRequest(request, post);

    if (request.DeactivatePoll)
    {
      Poll activePoll = _businessRules.GetActivePostPollIfExist(post);
      activePoll.IsActive = false;
    }

    if (request.Poll != null)
    {
      _businessRules.PostMustNotHaveActivePoll(post);
      AttachPollToPost(post, request.Poll);
    }

    _postRepository.Update(post);
    await _unitOfWork.SaveChangesAsync(cancellationToken);

    return new ReturnModel<NoData>()
    {
      Success = true,
      Message = "Post başarılı bir şekilde güncellendi.",
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<NoData>> RemoveAsync(
    Guid id,
    Guid currentUserId,
    string userRole,
    CancellationToken cancellationToken = default)
  {
    Post post = await _businessRules.GetPostIfExistAsync(id, enableTracking: true, cancellationToken: cancellationToken);

    _businessRules.UserMustBeOwnerOrAdmin(post.UserId, currentUserId, userRole);

    _postRepository.Delete(post);
    await _unitOfWork.SaveChangesAsync(cancellationToken);

    return new ReturnModel<NoData>()
    {
      Success = true,
      Message = "Post başarılı bir şekilde silindi.",
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<PostReactionResponseDto>> ReactAsync(
    Guid postId,
    Guid currentUserId,
    PostReactionType reactionType,
    CancellationToken cancellationToken = default)
  {
    Post post = await _businessRules.GetPostIfExistAsync(
      postId,
      enableTracking: false,
      cancellationToken: cancellationToken);

    _businessRules.PostMustBeActive(post);
    _businessRules.UserCannotReactToOwnPost(post, currentUserId);

    PostReactionResponseDto reactionData = await _unitOfWork.ExecuteInTransactionWithUniqueRetryAsync(async ct =>
    {
      PostReaction? existingReaction = await _postReactionRepository.GetAsync(
        predicate: r => r.PostId == postId && r.UserId == currentUserId,
        enableTracking: true,
        cancellationToken: ct);

      (PostReactionType? currentReaction, int likeDelta, int dislikeDelta) = await ApplyReactionAsync(
        postId,
        existingReaction,
        currentUserId,
        reactionType,
        ct);

      await _unitOfWork.SaveChangesAsync(ct);

      await _postRepository
        .Query(enableTracking: false)
        .Where(p => p.Id == postId)
        .ExecuteUpdateAsync(
          setters => setters
            .SetProperty(p => p.LikeCount, p => p.LikeCount + likeDelta > 0 ? p.LikeCount + likeDelta : 0)
            .SetProperty(p => p.DislikeCount, p => p.DislikeCount + dislikeDelta > 0 ? p.DislikeCount + dislikeDelta : 0),
          ct);

      var counts = await _postRepository
        .Query(enableTracking: false)
        .Where(p => p.Id == postId)
        .Select(p => new { p.LikeCount, p.DislikeCount })
        .FirstAsync(ct);

      return new PostReactionResponseDto(postId, counts.LikeCount, counts.DislikeCount, currentReaction);
    }, cancellationToken);

    return new ReturnModel<PostReactionResponseDto>()
    {
      Success = true,
      Message = "Tepki başarılı bir şekilde kaydedildi.",
      Data = reactionData,
      StatusCode = 200
    };
  }

  private async Task<(PostReactionType? CurrentReaction, int LikeDelta, int DislikeDelta)> ApplyReactionAsync(
    Guid postId,
    PostReaction? existingReaction,
    Guid currentUserId,
    PostReactionType reactionType,
    CancellationToken cancellationToken)
  {
    if (existingReaction == null)
    {
      var reaction = new PostReaction
      {
        PostId = postId,
        UserId = currentUserId,
        Type = reactionType
      };

      await _postReactionRepository.AddAsync(reaction, cancellationToken);

      int likeDelta = reactionType == PostReactionType.Like ? 1 : 0;
      int dislikeDelta = reactionType == PostReactionType.Dislike ? 1 : 0;

      return (reactionType, likeDelta, dislikeDelta);
    }

    if (existingReaction.Type == reactionType)
    {
      _postReactionRepository.Delete(existingReaction);

      int likeDelta = reactionType == PostReactionType.Like ? -1 : 0;
      int dislikeDelta = reactionType == PostReactionType.Dislike ? -1 : 0;

      return (null, likeDelta, dislikeDelta);
    }

    int switchLikeDelta = reactionType == PostReactionType.Like ? 1 : -1;
    int switchDislikeDelta = reactionType == PostReactionType.Dislike ? 1 : -1;

    existingReaction.Type = reactionType;
    _postReactionRepository.Update(existingReaction);

    return (reactionType, switchLikeDelta, switchDislikeDelta);
  }

  private static void AttachPollToPost(Post post, CreatePostPollRequest request)
  {
    List<string> pollOptions = request.Options
      .Where(option => !string.IsNullOrWhiteSpace(option))
      .Select(option => option.Trim())
      .ToList();

    post.Polls.Add(new Poll
    {
      Question = request.Question.Trim(),
      IsActive = true,
      PlayerId = null,
      Options = pollOptions
        .Select((label, index) => new PollOption
        {
          Label = label,
          SortOrder = index + 1,
          VoteCount = 0
        })
        .ToList()
    });
  }

  private static Expression<Func<Post, bool>> BuildListFilter(PostListQueryRequest query)
  {
    int? categoryId = query.CategoryId;
    Guid? userId = query.UserId;
    string? searchTerm = string.IsNullOrWhiteSpace(query.Search)
      ? null
      : query.Search.Trim();

    return post =>
      post.IsActive &&
      (!categoryId.HasValue || post.CategoryId == categoryId.Value) &&
      (!userId.HasValue || post.UserId == userId.Value) &&
      (searchTerm == null ||
       post.Title.Contains(searchTerm) ||
       post.User.Username.Contains(searchTerm) ||
       (post.Description != null && post.Description.Contains(searchTerm)));
  }

  private static Func<IQueryable<Post>, IOrderedQueryable<Post>> BuildListOrderBy(
    string? sort)
  {
    if (string.Equals(sort, "popular", StringComparison.OrdinalIgnoreCase))
    {
      return query => query
        .OrderByDescending(post => post.LikeCount)
        .ThenByDescending(post => post.CreatedDate)
        .ThenByDescending(post => post.Id);
    }

    if (string.Equals(sort, "discussed", StringComparison.OrdinalIgnoreCase))
    {
      return query => query
        .OrderByDescending(post => post.CommentCount)
        .ThenByDescending(post => post.CreatedDate)
        .ThenByDescending(post => post.Id);
    }

    return query => query
      .OrderByDescending(post => post.CreatedDate)
      .ThenByDescending(post => post.Id);
  }
}
