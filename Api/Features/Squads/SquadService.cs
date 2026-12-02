using System.Linq.Expressions;
using Api.Core.Repositories;
using Api.Core.Responses;
using Api.Features.Users;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Api.Features.Squads;

public class SquadService(
  ISquadRepository _squadRepository,
  ISquadSlotRepository _squadSlotRepository,
  ISquadRatingRepository _squadRatingRepository,
  IUserFollowRepository _userFollowRepository,
  SquadMapper _mapper,
  SquadBusinessRules _businessRules,
  IUnitOfWork _unitOfWork,
  IMemoryCache _memoryCache,
  IValidator<CreateSquadRequest> _createValidator,
  IValidator<UpdateSquadRequest> _updateValidator,
  IValidator<RateSquadRequest> _rateValidator) : ISquadService
{
  private static readonly TimeSpan TopRatedCacheDuration = TimeSpan.FromSeconds(60);
  private static readonly Func<IQueryable<Squad>, IQueryable<Squad>> DefaultPreviewInclude =
    query => query
      .Include(s => s.User)
      .Include(s => s.Slots)
        .ThenInclude(slot => slot.Player)
          .ThenInclude(player => player.Position)
      .Include(s => s.Slots)
        .ThenInclude(slot => slot.PositionRole);

  private static readonly Func<IQueryable<Squad>, IQueryable<Squad>> DefaultDetailInclude =
    query => query
      .Include(s => s.User)
      .Include(s => s.Slots)
        .ThenInclude(slot => slot.Player)
          .ThenInclude(player => player.Position)
      .Include(s => s.Slots)
        .ThenInclude(slot => slot.PositionRole);

  public async Task<ReturnModel<PagedResponse<SquadPreviewDto>>> GetAllAsync(
    Expression<Func<Squad, bool>>? filter = null,
    Func<IQueryable<Squad>, IQueryable<Squad>>? include = null,
    Func<IQueryable<Squad>, IOrderedQueryable<Squad>>? orderBy = null,
    int pageNumber = 1,
    int pageSize = 6,
    bool enableTracking = false,
    bool withDeleted = false,
    CancellationToken cancellationToken = default)
  {
    IQueryable<Squad> query = _squadRepository.Query(enableTracking, withDeleted);

    if (filter != null)
    {
      query = query.Where(filter);
    }

    int totalCount = await query.CountAsync(cancellationToken);

    IOrderedQueryable<Squad> orderedQuery = orderBy != null
      ? orderBy(query)
      : query.OrderByDescending(s => s.CreatedDate);

    IQueryable<Squad> pageQuery = orderedQuery
      .Skip((pageNumber - 1) * pageSize)
      .Take(pageSize);

    List<SquadPreviewDto> responseDtos = await ProjectPreviewDtosAsync(pageQuery, cancellationToken);
    var pagedResponse = new PagedResponse<SquadPreviewDto>(responseDtos, totalCount, pageNumber, pageSize);

    return new ReturnModel<PagedResponse<SquadPreviewDto>>()
    {
      Success = true,
      Message = "Kadro listesi başarılı bir şekilde getirildi.",
      Data = pagedResponse,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<PagedResponse<SquadPreviewDto>>> GetListAsync(
    SquadListQueryRequest query,
    Guid? ownerUserId = null,
    CancellationToken cancellationToken = default)
  {
    int pageNumber = query.PageNumber < 1 ? 1 : query.PageNumber;
    int pageSize = query.PageSize < 1 ? 6 : Math.Min(query.PageSize, 50);

    return await GetAllAsync(
      filter: BuildListFilter(query, ownerUserId),
      orderBy: BuildListOrderBy(query.Sort),
      pageNumber: pageNumber,
      pageSize: pageSize,
      cancellationToken: cancellationToken);
  }

  public async Task<ReturnModel<SquadResponseDto>> GetByIdAsync(
    Guid id,
    Guid? currentUserId = null,
    Func<IQueryable<Squad>, IQueryable<Squad>>? include = null,
    bool enableTracking = false,
    CancellationToken cancellationToken = default)
  {
    Squad squad = await _businessRules.GetSquadIfExistAsync(
      id,
      include: include ?? DefaultDetailInclude,
      enableTracking: false,
      cancellationToken);

    await _squadRepository.Query()
      .Where(s => s.Id == id)
      .ExecuteUpdateAsync(
        setters => setters.SetProperty(s => s.ViewCount, s => s.ViewCount + 1),
        cancellationToken);

    squad.ViewCount++;

    decimal? currentUserScore = null;
    bool isAuthorFollowedByCurrentUser = false;

    if (currentUserId.HasValue)
    {
      SquadRating? rating = await _squadRatingRepository.GetAsync(
        predicate: r => r.SquadId == id && r.UserId == currentUserId.Value,
        enableTracking: false,
        cancellationToken: cancellationToken);

      currentUserScore = rating?.Score;

      isAuthorFollowedByCurrentUser = await _userFollowRepository.AnyAsync(
        follow => follow.FollowerId == currentUserId.Value && follow.FollowingId == squad.UserId,
        cancellationToken);
    }

    SquadResponseDto response = _mapper.EntityToResponseDtoWithSlots(
      squad,
      currentUserScore,
      isAuthorFollowedByCurrentUser);

    return new ReturnModel<SquadResponseDto>()
    {
      Success = true,
      Message = "Kadro başarılı bir şekilde getirildi.",
      Data = response,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<CursorPagedResponse<SquadPreviewDto>>> GetRecentSquadsAsync(
    int count,
    DateTimeOffset? lastDateCursor = null,
    Guid? lastIdCursor = null,
    Func<IQueryable<Squad>, IQueryable<Squad>>? include = null,
    bool enableTracking = false,
    bool withDeleted = false,
    CancellationToken cancellationToken = default)
  {
    List<Squad> squads = await _squadRepository.GetRecentSquadsAsync(
      count + 1,
      lastDateCursor,
      lastIdCursor,
      include: include ?? DefaultPreviewInclude,
      enableTracking,
      withDeleted,
      cancellationToken);

    bool hasNextPage = squads.Count > count;
    var itemsToReturn = hasNextPage ? squads.Take(count).ToList() : squads;

    List<SquadPreviewDto> response = _mapper.EntityToPreviewDtoList(itemsToReturn);

    var pagedResponse = new CursorPagedResponse<SquadPreviewDto>
    {
      Items = response,
      NextCursorDate = itemsToReturn.LastOrDefault()?.CreatedDate,
      NextCursorId = itemsToReturn.LastOrDefault()?.Id.ToString(),
      HasNextPage = hasNextPage
    };

    return new ReturnModel<CursorPagedResponse<SquadPreviewDto>>()
    {
      Success = true,
      Message = "En son eklenen kadrolar başarılı bir şekilde getirildi.",
      Data = pagedResponse,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<List<SquadPreviewDto>>> GetTopRatedSquadsAsync(
    int count,
    Func<IQueryable<Squad>, IQueryable<Squad>>? include = null,
    bool enableTracking = false,
    bool withDeleted = false,
    CancellationToken cancellationToken = default)
  {
    bool canCache = include == null && !enableTracking && !withDeleted;
    string cacheKey = $"squads:top-rated:{count}";

    if (canCache && _memoryCache.TryGetValue(cacheKey, out List<SquadPreviewDto>? cached) && cached != null)
    {
      return new ReturnModel<List<SquadPreviewDto>>()
      {
        Success = true,
        Message = "En yüksek puanlı kadrolar başarılı bir şekilde getirildi.",
        Data = cached,
        StatusCode = 200
      };
    }

    IQueryable<Squad> topQuery = _squadRepository.Query(enableTracking, withDeleted)
      .OrderByDescending(s => s.AverageRating)
      .ThenByDescending(s => s.RatingCount)
      .ThenByDescending(s => s.CreatedDate)
      .Take(count);

    List<SquadPreviewDto> response = await ProjectPreviewDtosAsync(topQuery, cancellationToken);

    if (canCache)
    {
      _memoryCache.Set(cacheKey, response, TopRatedCacheDuration);
    }

    return new ReturnModel<List<SquadPreviewDto>>()
    {
      Success = true,
      Message = "En yüksek puanlı kadrolar başarılı bir şekilde getirildi.",
      Data = response,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<PagedResponse<SquadPreviewDto>>> GetByUserIdAsync(
    Guid userId,
    SquadListQueryRequest query,
    CancellationToken cancellationToken = default)
  {
    ReturnModel<PagedResponse<SquadPreviewDto>> result = await GetListAsync(
      query: query,
      ownerUserId: userId,
      cancellationToken: cancellationToken);

    return new ReturnModel<PagedResponse<SquadPreviewDto>>()
    {
      Success = true,
      Message = "Kullanıcının kadroları başarılı bir şekilde getirildi.",
      Data = result.Data,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<MySquadStatsDto>> GetMyStatsAsync(
    Guid currentUserId,
    CancellationToken cancellationToken = default)
  {
    var aggregated = await _squadRepository.Query(enableTracking: false)
      .Where(squad => squad.UserId == currentUserId)
      .GroupBy(_ => 1)
      .Select(g => new
      {
        TotalSquads = g.Count(),
        TotalViewCount = g.Sum(squad => squad.ViewCount),
        RatedCount = g.Count(squad => squad.RatingCount > 0),
        RatedSum = g.Sum(squad => squad.RatingCount > 0 ? squad.AverageRating : 0m)
      })
      .FirstOrDefaultAsync(cancellationToken);

    int totalSquads = aggregated?.TotalSquads ?? 0;
    int totalViewCount = aggregated?.TotalViewCount ?? 0;
    decimal averageRating = aggregated != null && aggregated.RatedCount > 0
      ? aggregated.RatedSum / aggregated.RatedCount
      : 0m;

    return new ReturnModel<MySquadStatsDto>()
    {
      Success = true,
      Message = "Kullanıcı kadro istatistikleri başarılı bir şekilde getirildi.",
      Data = new MySquadStatsDto(totalSquads, totalViewCount, averageRating),
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<CreatedSquadResponseDto>> AddAsync(
    CreateSquadRequest request,
    Guid currentUserId,
    CancellationToken cancellationToken = default)
  {
    var validationResult = await _createValidator.ValidateAsync(request, cancellationToken);

    if (!validationResult.IsValid)
    {
      throw new ValidationException(validationResult.Errors);
    }

    _businessRules.SlotsMustBeValid(request.Formation, request.Slots);
    _businessRules.SetPiecePlayersMustBeStarters(
      request.Slots,
      request.CaptainPlayerId,
      request.CornerTakerPlayerId,
      request.FreeKickTakerPlayerId);
    await _businessRules.PlayersMustExistAndBeActiveAsync(request.Slots, cancellationToken);
    await _businessRules.SlotRolesMustMatchCatalogPositionsAsync(request.Slots, cancellationToken);

    Squad squad = _mapper.CreateToEntity(request);
    squad.UserId = currentUserId;

    await _squadRepository.AddAsync(squad, cancellationToken);
    await AddSlotsAsync(squad.Id, request.Slots, cancellationToken);
    await _unitOfWork.SaveChangesAsync(cancellationToken);

    CreatedSquadResponseDto response = _mapper.EntityToCreatedResponseDto(squad);

    return new ReturnModel<CreatedSquadResponseDto>()
    {
      Success = true,
      Message = "Kadro başarılı bir şekilde oluşturuldu.",
      Data = response,
      StatusCode = 201
    };
  }

  public async Task<ReturnModel<NoData>> UpdateAsync(
    UpdateSquadRequest request,
    Guid currentUserId,
    string userRole,
    CancellationToken cancellationToken = default)
  {
    var validationResult = await _updateValidator.ValidateAsync(request, cancellationToken);

    if (!validationResult.IsValid)
    {
      throw new ValidationException(validationResult.Errors);
    }

    _businessRules.SlotsMustBeValid(request.Formation, request.Slots);
    _businessRules.SetPiecePlayersMustBeStarters(
      request.Slots,
      request.CaptainPlayerId,
      request.CornerTakerPlayerId,
      request.FreeKickTakerPlayerId);
    await _businessRules.PlayersMustExistAndBeActiveAsync(request.Slots, cancellationToken);
    await _businessRules.SlotRolesMustMatchCatalogPositionsAsync(request.Slots, cancellationToken);

    Squad squad = await _businessRules.GetSquadIfExistAsync(
      request.Id,
      include: query => query.Include(s => s.Slots),
      enableTracking: true,
      cancellationToken: cancellationToken);

    _businessRules.UserMustBeOwnerOrAdmin(squad.UserId, currentUserId, userRole);

    _mapper.UpdateEntityFromRequest(request, squad);
    await ReplaceSlotsAsync(squad, request.Slots, cancellationToken);

    _squadRepository.Update(squad);
    await _unitOfWork.SaveChangesAsync(cancellationToken);

    return new ReturnModel<NoData>()
    {
      Success = true,
      Message = "Kadro başarılı bir şekilde güncellendi.",
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<NoData>> RemoveAsync(
    Guid id,
    Guid currentUserId,
    string userRole,
    CancellationToken cancellationToken = default)
  {
    Squad squad = await _businessRules.GetSquadIfExistAsync(
      id,
      enableTracking: true,
      cancellationToken: cancellationToken);

    _businessRules.UserMustBeOwnerOrAdmin(squad.UserId, currentUserId, userRole);

    _squadRepository.Delete(squad);
    await _unitOfWork.SaveChangesAsync(cancellationToken);

    return new ReturnModel<NoData>()
    {
      Success = true,
      Message = "Kadro başarılı bir şekilde silindi.",
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<SquadRatingResponseDto>> RateAsync(
    Guid squadId,
    RateSquadRequest request,
    Guid currentUserId,
    CancellationToken cancellationToken = default)
  {
    var validationResult = await _rateValidator.ValidateAsync(request, cancellationToken);

    if (!validationResult.IsValid)
    {
      throw new ValidationException(validationResult.Errors);
    }

    _businessRules.ScoreMustBeValid(request.Score);

    Squad squad = await _businessRules.GetSquadIfExistAsync(
      squadId,
      enableTracking: false,
      cancellationToken: cancellationToken);

    _businessRules.UserCannotRateOwnSquad(squad.UserId, currentUserId);

    (decimal averageRating, int ratingCount) = await _unitOfWork.ExecuteInTransactionWithUniqueRetryAsync(async ct =>
    {
      SquadRating? existingRating = await _squadRatingRepository.GetAsync(
        predicate: r => r.SquadId == squadId && r.UserId == currentUserId,
        enableTracking: true,
        cancellationToken: ct);

      if (existingRating == null)
      {
        await _squadRatingRepository.AddAsync(
          new SquadRating
          {
            SquadId = squadId,
            UserId = currentUserId,
            Score = request.Score
          },
          ct);
      }
      else
      {
        existingRating.Score = request.Score;
        _squadRatingRepository.Update(existingRating);
      }

      await _unitOfWork.SaveChangesAsync(ct);

      return await RecalculateSquadRatingAsync(squadId, ct);
    }, cancellationToken);

    return new ReturnModel<SquadRatingResponseDto>()
    {
      Success = true,
      Message = "Kadro puanı başarılı bir şekilde kaydedildi.",
      Data = new SquadRatingResponseDto(
        squadId,
        request.Score,
        averageRating,
        ratingCount),
      StatusCode = 200
    };
  }

  private async Task AddSlotsAsync(
    Guid squadId,
    IReadOnlyList<SquadSlotRequest> slots,
    CancellationToken cancellationToken)
  {
    foreach (var slotRequest in slots.OrderBy(s => s.SortOrder).ThenBy(s => s.SlotKey))
    {
      await _squadSlotRepository.AddAsync(
        new SquadSlot
        {
          SquadId = squadId,
          SlotKey = slotRequest.SlotKey,
          SortOrder = slotRequest.SortOrder,
          PlayerId = slotRequest.PlayerId,
          PositionRoleId = slotRequest.PositionRoleId
        },
        cancellationToken);
    }
  }

  private async Task ReplaceSlotsAsync(
    Squad squad,
    IReadOnlyList<SquadSlotRequest> slots,
    CancellationToken cancellationToken)
  {
    if (squad.Slots.Count > 0)
    {
      _squadSlotRepository.DeleteRange(squad.Slots);
    }

    await AddSlotsAsync(squad.Id, slots, cancellationToken);
  }

  private async Task<(decimal AverageRating, int RatingCount)> RecalculateSquadRatingAsync(
    Guid squadId,
    CancellationToken cancellationToken)
  {
    var summary = await _squadRatingRepository
      .Query(enableTracking: false)
      .Where(r => r.SquadId == squadId)
      .GroupBy(_ => 1)
      .Select(g => new
      {
        Count = g.Count(),
        Average = g.Average(r => r.Score)
      })
      .FirstOrDefaultAsync(cancellationToken);

    int ratingCount = summary?.Count ?? 0;
    decimal averageRating = summary == null
      ? 0m
      : Math.Round(summary.Average, 2);

    await _squadRepository
      .Query(enableTracking: false)
      .Where(s => s.Id == squadId)
      .ExecuteUpdateAsync(
        setters => setters
          .SetProperty(s => s.RatingCount, ratingCount)
          .SetProperty(s => s.AverageRating, averageRating),
        cancellationToken);

    return (averageRating, ratingCount);
  }

  private static Expression<Func<Squad, bool>>? BuildListFilter(
    SquadListQueryRequest query,
    Guid? ownerUserId)
  {
    string? searchTerm = string.IsNullOrWhiteSpace(query.Search)
      ? null
      : query.Search.Trim();

    if (ownerUserId.HasValue)
    {
      Guid resolvedOwnerUserId = ownerUserId.Value;

      if (searchTerm == null)
      {
        return squad => squad.UserId == resolvedOwnerUserId;
      }

      return squad =>
        squad.UserId == resolvedOwnerUserId &&
        squad.Title.Contains(searchTerm);
    }

    if (searchTerm == null)
    {
      return null;
    }

    return squad =>
      squad.Title.Contains(searchTerm) ||
      squad.User.Username.Contains(searchTerm);
  }

  private static Func<IQueryable<Squad>, IOrderedQueryable<Squad>> BuildListOrderBy(
    string? sort)
  {
    if (string.Equals(sort, "topRated", StringComparison.OrdinalIgnoreCase))
    {
      return query => query
        .OrderByDescending(squad => squad.AverageRating)
        .ThenByDescending(squad => squad.RatingCount)
        .ThenByDescending(squad => squad.CreatedDate)
        .ThenByDescending(squad => squad.Id);
    }

    return query => query
      .OrderByDescending(squad => squad.CreatedDate)
      .ThenByDescending(squad => squad.Id);
  }

  private static async Task<List<SquadPreviewDto>> ProjectPreviewDtosAsync(
    IQueryable<Squad> query,
    CancellationToken cancellationToken)
  {
    var rows = await query
      .Select(s => new
      {
        s.Id,
        s.Title,
        s.Formation,
        s.Notes,
        s.AttackStyle,
        s.DefenseLine,
        s.Tempo,
        s.CaptainPlayerId,
        s.CornerTakerPlayerId,
        s.FreeKickTakerPlayerId,
        s.UserId,
        AuthorUsername = s.User.Username,
        AuthorDisplayTag = s.User.DisplayTag,
        AuthorProfileImageUrl = s.User.ProfileImageUrl,
        s.AverageRating,
        s.RatingCount,
        s.ViewCount,
        s.CommentCount,
        s.CreatedDate,
        Slots = s.Slots
          .OrderBy(slot => slot.SortOrder)
          .ThenBy(slot => slot.SlotKey)
          .Select(slot => new
          {
            slot.Id,
            slot.SlotKey,
            slot.SortOrder,
            slot.PlayerId,
            PlayerName = slot.Player.Name,
            PlayerImageUrl = slot.Player.ImageUrl,
            PositionAbbreviation = slot.Player.Position.Abbreviation,
            PositionName = slot.Player.Position.Name,
            PlayerShirtNumber = slot.Player.ShirtNumber,
            PlayerDateOfBirth = slot.Player.DateOfBirth,
            PlayerMarketValue = slot.Player.MarketValue,
            PlayerCategory = slot.Player.Category,
            slot.PositionRoleId,
            PositionRoleName = slot.PositionRole != null ? slot.PositionRole.Name : null,
            PositionRoleDescription = slot.PositionRole != null ? slot.PositionRole.Description : null
          })
          .ToList()
      })
      .ToListAsync(cancellationToken);

    DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);

    return rows
      .Select(row => new SquadPreviewDto(
        row.Id,
        row.Title,
        row.Formation,
        row.Notes,
        row.AttackStyle,
        row.DefenseLine,
        row.Tempo,
        row.CaptainPlayerId,
        row.CornerTakerPlayerId,
        row.FreeKickTakerPlayerId,
        row.UserId,
        row.AuthorUsername,
        row.AuthorDisplayTag,
        row.AuthorProfileImageUrl,
        row.AverageRating,
        row.RatingCount,
        row.ViewCount,
        row.CommentCount,
        row.CreatedDate,
        row.Slots
          .Select(slot => new SquadSlotResponseDto(
            slot.Id,
            slot.SlotKey,
            slot.SortOrder,
            slot.PlayerId,
            slot.PlayerName,
            slot.PlayerImageUrl,
            slot.PositionAbbreviation,
            slot.PositionName,
            slot.PlayerShirtNumber,
            CalculateAge(slot.PlayerDateOfBirth, today),
            slot.PlayerMarketValue,
            slot.PlayerCategory,
            slot.PositionRoleId,
            slot.PositionRoleName,
            slot.PositionRoleDescription))
          .ToList()))
      .ToList();
  }

  private static int CalculateAge(DateOnly dateOfBirth, DateOnly today)
  {
    if (dateOfBirth == default)
    {
      return 0;
    }

    int age = today.Year - dateOfBirth.Year;

    if (today < dateOfBirth.AddYears(age))
    {
      age--;
    }

    return Math.Max(0, age);
  }
}
