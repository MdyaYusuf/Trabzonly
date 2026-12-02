using System.Linq.Expressions;
using Api.Core.Exceptions;
using Api.Core.Repositories;
using Api.Core.Responses;
using Api.Features.Posts;
using Api.Features.Squads;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Comments;

public class CommentService(
  ICommentRepository _commentRepository,
  ICommentReactionRepository _commentReactionRepository,
  IPostRepository _postRepository,
  ISquadRepository _squadRepository,
  CommentMapper _mapper,
  CommentBusinessRules _businessRules,
  IUnitOfWork _unitOfWork,
  IValidator<CreateCommentRequest> _createValidator,
  IValidator<UpdateCommentRequest> _updateValidator) : ICommentService
{
  public async Task<ReturnModel<PagedResponse<CommentResponseDto>>> GetAllAsync(
    Expression<Func<Comment, bool>>? filter = null,
    Func<IQueryable<Comment>, IQueryable<Comment>>? include = null,
    Func<IQueryable<Comment>, IOrderedQueryable<Comment>>? orderBy = null,
    int pageNumber = 1,
    int pageSize = 10,
    bool enableTracking = false,
    bool withDeleted = false,
    Guid? currentUserId = null,
    CancellationToken cancellationToken = default)
  {
    var (comments, totalCount) = await _commentRepository.GetPagedListAsync(
      pageNumber,
      pageSize,
      filter,
      include: include ?? (query => query.Include(c => c.User)),
      orderBy: orderBy ?? (query => query.OrderByDescending(c => c.CreatedDate)),
      enableTracking,
      withDeleted,
      cancellationToken);

    List<CommentResponseDto> responseDtos = await MapWithReactionsAsync(
      comments,
      currentUserId,
      cancellationToken);

    var pagedResponse = new PagedResponse<CommentResponseDto>(responseDtos, totalCount, pageNumber, pageSize);

    return new ReturnModel<PagedResponse<CommentResponseDto>>()
    {
      Success = true,
      Message = "Yorum listesi başarılı bir şekilde getirildi.",
      Data = pagedResponse,
      StatusCode = 200
    };
  }

  public Task<ReturnModel<CursorPagedResponse<CommentResponseDto>>> GetRecentCommentsAsync(
    CommentRecentQueryRequest query,
    Guid? currentUserId = null,
    CancellationToken cancellationToken = default)
  {
    int count = query.Count < 1 ? 10 : Math.Min(query.Count, 50);

    return GetRecentCommentsAsync(
      count: count,
      filter: BuildRecentFilter(query),
      lastDateCursor: query.LastDate,
      lastIdCursor: query.LastId,
      include: BuildRecentInclude(query),
      orderBy: BuildRecentOrderBy(query.Sort),
      currentUserId: currentUserId,
      cancellationToken: cancellationToken);
  }

  public async Task<ReturnModel<CursorPagedResponse<CommentResponseDto>>> GetRecentCommentsAsync(
    int count,
    Expression<Func<Comment, bool>>? filter = null,
    DateTimeOffset? lastDateCursor = null,
    Guid? lastIdCursor = null,
    Func<IQueryable<Comment>, IQueryable<Comment>>? include = null,
    Func<IQueryable<Comment>, IOrderedQueryable<Comment>>? orderBy = null,
    bool enableTracking = false,
    bool withDeleted = false,
    Guid? currentUserId = null,
    CancellationToken cancellationToken = default)
  {
    List<Comment> comments = await _commentRepository.GetRecentCommentsAsync(
      count + 1,
      filter,
      lastDateCursor,
      lastIdCursor,
      include: include ?? (query => query.Include(c => c.User)),
      orderBy: orderBy,
      enableTracking,
      withDeleted,
      cancellationToken);

    bool hasNextPage = comments.Count > count;
    var itemsToReturn = hasNextPage ? comments.Take(count).ToList() : comments;

    List<Comment> flatComments = [];

    foreach (Comment comment in itemsToReturn)
    {
      flatComments.Add(comment);

      if (comment.Replies.Count > 0)
      {
        flatComments.AddRange(
          comment.Replies
            .Where(r => r.IsApproved)
            .OrderBy(r => r.CreatedDate)
            .ThenBy(r => r.Id));
      }
    }

    List<CommentResponseDto> response = await MapWithReactionsAsync(
      flatComments,
      currentUserId,
      cancellationToken);

    var pagedResponse = new CursorPagedResponse<CommentResponseDto>
    {
      Items = response,
      NextCursorDate = itemsToReturn.LastOrDefault()?.CreatedDate,
      NextCursorId = itemsToReturn.LastOrDefault()?.Id.ToString(),
      HasNextPage = hasNextPage
    };

    return new ReturnModel<CursorPagedResponse<CommentResponseDto>>()
    {
      Success = true,
      Message = "Yorumlar başarılı bir şekilde getirildi.",
      Data = pagedResponse,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<CommentResponseDto>> GetByIdAsync(
    Guid id,
    Func<IQueryable<Comment>, IQueryable<Comment>>? include = null,
    bool enableTracking = false,
    Guid? currentUserId = null,
    CancellationToken cancellationToken = default)
  {
    Comment comment = await _businessRules.GetCommentIfExistAsync(
      id,
      include: include ?? (query => query.Include(c => c.User)),
      enableTracking,
      cancellationToken);

    List<CommentResponseDto> mapped = await MapWithReactionsAsync(
      [comment],
      currentUserId,
      cancellationToken);

    return new ReturnModel<CommentResponseDto>()
    {
      Success = true,
      Message = "Yorum başarılı bir şekilde getirildi.",
      Data = mapped[0],
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<CreatedCommentResponseDto>> AddAsync(
    CreateCommentRequest request,
    Guid currentUserId,
    string userRole,
    CancellationToken cancellationToken = default)
  {
    var validationResult = await _createValidator.ValidateAsync(request, cancellationToken);

    if (!validationResult.IsValid)
    {
      throw new ValidationException(validationResult.Errors);
    }

    await _businessRules.UserCannotExceedDailyCommentLimitAsync(currentUserId, userRole, cancellationToken);
    await _businessRules.UserMustWaitBetweenCommentsAsync(currentUserId, userRole, cancellationToken);
    await _businessRules.CommentContentCannotBeDuplicatedByUserAsync(currentUserId, request.Content, cancellationToken);

    Comment comment = _mapper.CreateToEntity(request);
    comment.UserId = currentUserId;
    comment.IsApproved = true;

    if (request.ParentCommentId.HasValue)
    {
      Comment parent = await _businessRules.GetCommentIfExistAsync(
        request.ParentCommentId.Value,
        cancellationToken: cancellationToken);

      comment.PostId ??= parent.PostId;
      comment.PlayerId ??= parent.PlayerId;
      comment.SquadId ??= parent.SquadId;
    }

    await _unitOfWork.ExecuteInTransactionAsync(async ct =>
    {
      await _commentRepository.AddAsync(comment, ct);
      await _unitOfWork.SaveChangesAsync(ct);

      if (comment.PostId.HasValue)
      {
        await AdjustPostCommentCountAsync(comment.PostId.Value, delta: 1, ct);
      }

      if (comment.SquadId.HasValue)
      {
        await AdjustSquadCommentCountAsync(comment.SquadId.Value, delta: 1, ct);
      }
    }, cancellationToken);

    CreatedCommentResponseDto response = _mapper.EntityToCreatedResponseDto(comment);

    return new ReturnModel<CreatedCommentResponseDto>()
    {
      Success = true,
      Message = "Yorum başarılı bir şekilde eklendi.",
      Data = response,
      StatusCode = 201
    };
  }

  public async Task<ReturnModel<NoData>> UpdateAsync(
    UpdateCommentRequest request,
    Guid currentUserId,
    string userRole,
    CancellationToken cancellationToken = default)
  {
    var validationResult = await _updateValidator.ValidateAsync(request, cancellationToken);

    if (!validationResult.IsValid)
    {
      throw new ValidationException(validationResult.Errors);
    }

    Comment comment = await _businessRules.GetCommentIfExistAsync(request.Id, enableTracking: true, cancellationToken: cancellationToken);

    _businessRules.UserMustBeOwnerOrAdmin(comment.UserId, currentUserId, userRole);

    _mapper.UpdateEntityFromRequest(request, comment);

    _commentRepository.Update(comment);
    await _unitOfWork.SaveChangesAsync(cancellationToken);

    return new ReturnModel<NoData>()
    {
      Success = true,
      Message = "Yorum başarılı bir şekilde güncellendi.",
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<NoData>> RemoveAsync(
    Guid id,
    Guid currentUserId,
    string userRole,
    CancellationToken cancellationToken = default)
  {
    Comment comment = await _businessRules.GetCommentIfExistAsync(id, enableTracking: true, cancellationToken: cancellationToken);

    _businessRules.UserMustBeOwnerOrAdmin(comment.UserId, currentUserId, userRole);

    Guid? postId = comment.PostId;
    Guid? squadId = comment.SquadId;

    await _unitOfWork.ExecuteInTransactionAsync(async ct =>
    {
      _commentRepository.Delete(comment);
      await _unitOfWork.SaveChangesAsync(ct);

      if (postId.HasValue)
      {
        await AdjustPostCommentCountAsync(postId.Value, delta: -1, ct);
      }

      if (squadId.HasValue)
      {
        await AdjustSquadCommentCountAsync(squadId.Value, delta: -1, ct);
      }
    }, cancellationToken);

    return new ReturnModel<NoData>()
    {
      Success = true,
      Message = "Yorum başarılı bir şekilde silindi.",
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<CommentReactionResponseDto>> ReactAsync(
    Guid commentId,
    Guid currentUserId,
    CommentReactionType reactionType,
    CancellationToken cancellationToken = default)
  {
    Comment comment = await _businessRules.GetCommentIfExistAsync(
      commentId,
      enableTracking: false,
      cancellationToken: cancellationToken);

    _businessRules.UserCannotReactToOwnComment(comment, currentUserId);

    CommentReactionResponseDto reactionData = await _unitOfWork.ExecuteInTransactionWithUniqueRetryAsync(async ct =>
    {
      CommentReaction? existingReaction = await _commentReactionRepository.GetAsync(
        predicate: r => r.CommentId == commentId && r.UserId == currentUserId,
        enableTracking: true,
        cancellationToken: ct);

      (CommentReactionType? currentReaction, int likeDelta, int dislikeDelta) = await ApplyReactionAsync(
        commentId,
        existingReaction,
        currentUserId,
        reactionType,
        ct);

      await _unitOfWork.SaveChangesAsync(ct);

      await _commentRepository
        .Query(enableTracking: false)
        .Where(c => c.Id == commentId)
        .ExecuteUpdateAsync(
          setters => setters
            .SetProperty(c => c.LikeCount, c => c.LikeCount + likeDelta > 0 ? c.LikeCount + likeDelta : 0)
            .SetProperty(c => c.DislikeCount, c => c.DislikeCount + dislikeDelta > 0 ? c.DislikeCount + dislikeDelta : 0),
          ct);

      var counts = await _commentRepository
        .Query(enableTracking: false)
        .Where(c => c.Id == commentId)
        .Select(c => new { c.LikeCount, c.DislikeCount })
        .FirstAsync(ct);

      return new CommentReactionResponseDto(
        commentId,
        counts.LikeCount,
        counts.DislikeCount,
        currentReaction);
    }, cancellationToken);

    return new ReturnModel<CommentReactionResponseDto>()
    {
      Success = true,
      Message = "Tepki başarılı bir şekilde kaydedildi.",
      Data = reactionData,
      StatusCode = 200
    };
  }

  private async Task<(CommentReactionType? CurrentReaction, int LikeDelta, int DislikeDelta)> ApplyReactionAsync(
    Guid commentId,
    CommentReaction? existingReaction,
    Guid currentUserId,
    CommentReactionType reactionType,
    CancellationToken cancellationToken)
  {
    if (existingReaction == null)
    {
      var reaction = new CommentReaction
      {
        CommentId = commentId,
        UserId = currentUserId,
        Type = reactionType
      };

      await _commentReactionRepository.AddAsync(reaction, cancellationToken);

      int likeDelta = reactionType == CommentReactionType.Like ? 1 : 0;
      int dislikeDelta = reactionType == CommentReactionType.Dislike ? 1 : 0;

      return (reactionType, likeDelta, dislikeDelta);
    }

    if (existingReaction.Type == reactionType)
    {
      _commentReactionRepository.Delete(existingReaction);

      int likeDelta = reactionType == CommentReactionType.Like ? -1 : 0;
      int dislikeDelta = reactionType == CommentReactionType.Dislike ? -1 : 0;

      return (null, likeDelta, dislikeDelta);
    }

    int switchLikeDelta = reactionType == CommentReactionType.Like ? 1 : -1;
    int switchDislikeDelta = reactionType == CommentReactionType.Dislike ? 1 : -1;

    existingReaction.Type = reactionType;
    _commentReactionRepository.Update(existingReaction);

    return (reactionType, switchLikeDelta, switchDislikeDelta);
  }

  private async Task<List<CommentResponseDto>> MapWithReactionsAsync(
    List<Comment> comments,
    Guid? currentUserId,
    CancellationToken cancellationToken)
  {
    List<CommentResponseDto> responseDtos = _mapper.EntityToResponseDtoList(comments);

    if (!currentUserId.HasValue || responseDtos.Count == 0)
    {
      return responseDtos;
    }

    List<Guid> commentIds = responseDtos.Select(c => c.Id).ToList();
    Guid userId = currentUserId.Value;

    List<CommentReaction> reactions = await _commentReactionRepository.GetAllAsync(
      filter: r => r.UserId == userId && commentIds.Contains(r.CommentId),
      enableTracking: false,
      cancellationToken: cancellationToken);

    Dictionary<Guid, CommentReactionType> reactionByCommentId = reactions
      .ToDictionary(r => r.CommentId, r => r.Type);

    return responseDtos
      .Select(dto =>
      {
        if (reactionByCommentId.TryGetValue(dto.Id, out CommentReactionType reactionType))
        {
          return dto with { CurrentUserReaction = reactionType };
        }

        return dto;
      })
      .ToList();
  }

  private async Task AdjustPostCommentCountAsync(
    Guid postId,
    int delta,
    CancellationToken cancellationToken)
  {
    int updated = await _postRepository
      .Query(enableTracking: false)
      .Where(p => p.Id == postId)
      .ExecuteUpdateAsync(
        setters => setters.SetProperty(
          p => p.CommentCount,
          p => p.CommentCount + delta > 0 ? p.CommentCount + delta : 0),
        cancellationToken);

    if (updated == 0)
    {
      throw new NotFoundException($"{postId} numaralı post bulunamadı.");
    }
  }

  private async Task AdjustSquadCommentCountAsync(
    Guid squadId,
    int delta,
    CancellationToken cancellationToken)
  {
    int updated = await _squadRepository
      .Query(enableTracking: false)
      .Where(s => s.Id == squadId)
      .ExecuteUpdateAsync(
        setters => setters.SetProperty(
          s => s.CommentCount,
          s => s.CommentCount + delta > 0 ? s.CommentCount + delta : 0),
        cancellationToken);

    if (updated == 0)
    {
      throw new NotFoundException($"{squadId} numaralı kadro bulunamadı.");
    }
  }

  private static Expression<Func<Comment, bool>>? BuildRecentFilter(
    CommentRecentQueryRequest query)
  {
    if (query.PostId.HasValue)
    {
      Guid resolvedPostId = query.PostId.Value;
      return c => c.PostId == resolvedPostId && c.ParentCommentId == null;
    }

    if (query.PlayerId.HasValue)
    {
      int resolvedPlayerId = query.PlayerId.Value;
      return c => c.PlayerId == resolvedPlayerId && c.ParentCommentId == null;
    }

    if (query.SquadId.HasValue)
    {
      Guid resolvedSquadId = query.SquadId.Value;
      return c => c.SquadId == resolvedSquadId && c.ParentCommentId == null;
    }

    return null;
  }

  private static Func<IQueryable<Comment>, IQueryable<Comment>>? BuildRecentInclude(
    CommentRecentQueryRequest query)
  {
    if (!query.PostId.HasValue && !query.PlayerId.HasValue && !query.SquadId.HasValue)
    {
      return null;
    }

    return q => q
      .Include(c => c.User)
      .Include(c => c.Replies)
      .ThenInclude(r => r.User);
  }

  private static Func<IQueryable<Comment>, IOrderedQueryable<Comment>>? BuildRecentOrderBy(
    string? sort)
  {
    if (!string.Equals(sort, "liked", StringComparison.OrdinalIgnoreCase))
    {
      return null;
    }

    return query => query
      .OrderByDescending(c => c.LikeCount)
      .ThenByDescending(c => c.CreatedDate)
      .ThenByDescending(c => c.Id);
  }
}
