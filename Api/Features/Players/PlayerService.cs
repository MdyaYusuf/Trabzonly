using System.Linq.Expressions;
using Api.Core.Helpers;
using Api.Core.Repositories;
using Api.Core.Responses;
using Api.Features.Positions;
using Api.Features.Seasons;
using Api.Features.Stats;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Api.Features.Players;

public class PlayerService(
  IPlayerRepository _playerRepository,
  IPlayerRatingRepository _playerRatingRepository,
  ISeasonRepository _seasonRepository,
  PlayerMapper _mapper,
  PlayerBusinessRules _businessRules,
  IUnitOfWork _unitOfWork,
  IMemoryCache _memoryCache,
  IValidator<CreatePlayerRequest> _createValidator,
  IValidator<UpdatePlayerRequest> _updateValidator,
  IValidator<RatePlayerRequest> _rateValidator) : IPlayerService
{
  private const string CurrentSeasonIdCacheKey = "players:current-season-id";
  private const string LegendSeasonIdCacheKey = "players:kariyer-season-id";
  private static readonly TimeSpan SeasonIdCacheDuration = TimeSpan.FromMinutes(5);
  private static readonly TimeSpan RosterOverviewCacheDuration = TimeSpan.FromMinutes(2);
  private static readonly TimeSpan SidebarListCacheDuration = TimeSpan.FromSeconds(60);
  public async Task<ReturnModel<PagedResponse<PlayerResponseDto>>> GetAllAsync(
    Expression<Func<Player, bool>>? filter = null,
    Func<IQueryable<Player>, IQueryable<Player>>? include = null,
    Func<IQueryable<Player>, IOrderedQueryable<Player>>? orderBy = null,
    int pageNumber = 1,
    int pageSize = 10,
    bool enableTracking = false,
    bool withDeleted = false,
    CancellationToken cancellationToken = default)
  {
    Func<IQueryable<Player>, IQueryable<Player>> resolvedInclude = include
      ?? BuildDefaultInclude(await ResolveCurrentSeasonIdAsync(cancellationToken));

    var (players, totalCount) = await _playerRepository.GetPagedListAsync(
      pageNumber,
      pageSize,
      filter,
      include: resolvedInclude,
      orderBy: orderBy ?? (query => query.OrderBy(p => p.Name)),
      enableTracking,
      withDeleted,
      cancellationToken);

    List<PlayerResponseDto> responseDtos = await MapPlayersAsync(players, cancellationToken);
    var pagedResponse = new PagedResponse<PlayerResponseDto>(responseDtos, totalCount, pageNumber, pageSize);

    return new ReturnModel<PagedResponse<PlayerResponseDto>>()
    {
      Success = true,
      Message = "Oyuncu listesi başarılı bir şekilde getirildi.",
      Data = pagedResponse,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<PagedResponse<PlayerResponseDto>>> GetRosterAsync(
    PlayerListQueryRequest query,
    CancellationToken cancellationToken = default)
  {
    int pageNumber = query.PageNumber < 1 ? 1 : query.PageNumber;
    int pageSize = query.PageSize < 1 ? 12 : Math.Min(query.PageSize, 200);
    int? statsSeasonId = await ResolveStatsSeasonIdAsync(query.Category, cancellationToken);

    return await GetAllAsync(
      filter: BuildListFilter(query),
      include: BuildDefaultInclude(statsSeasonId),
      orderBy: BuildListOrderBy(query.Sort, statsSeasonId),
      pageNumber: pageNumber,
      pageSize: pageSize,
      cancellationToken: cancellationToken);
  }

  public async Task<ReturnModel<PagedResponse<PlayerResponseDto>>> GetAdminRosterAsync(
    PlayerAdminListQueryRequest query,
    CancellationToken cancellationToken = default)
  {
    int pageNumber = query.PageNumber < 1 ? 1 : query.PageNumber;
    int pageSize = query.PageSize < 1 ? 12 : Math.Min(query.PageSize, 200);
    int? statsSeasonId = await ResolveStatsSeasonIdAsync(query.Category, cancellationToken);

    return await GetAllAsync(
      filter: BuildAdminListFilter(query),
      include: BuildDefaultInclude(statsSeasonId),
      orderBy: BuildListOrderBy(query.Sort, statsSeasonId),
      pageNumber: pageNumber,
      pageSize: pageSize,
      cancellationToken: cancellationToken);
  }

  public async Task<ReturnModel<PlayerRosterOverviewDto>> GetRosterOverviewAsync(
    PlayerCategory category = PlayerCategory.Current,
    CancellationToken cancellationToken = default)
  {
    string cacheKey = $"players:roster-overview:{(int)category}";

    if (!_memoryCache.TryGetValue(cacheKey, out PlayerRosterOverviewDto? overview) || overview == null)
    {
      int? currentSeasonId = await ResolveCurrentSeasonIdAsync(cancellationToken);
      overview = await _playerRepository.GetRosterOverviewAsync(
        category,
        currentSeasonId,
        cancellationToken);

      _memoryCache.Set(cacheKey, overview, RosterOverviewCacheDuration);
    }

    return new ReturnModel<PlayerRosterOverviewDto>()
    {
      Success = true,
      Message = "Kadro özeti başarılı bir şekilde getirildi.",
      Data = overview,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<PlayerResponseDto>> GetByIdAsync(
    int id,
    Guid? currentUserId = null,
    Func<IQueryable<Player>, IQueryable<Player>>? include = null,
    bool enableTracking = false,
    CancellationToken cancellationToken = default)
  {
    Player player = await _businessRules.GetPlayerIfExistAsync(
      id,
      include: include ?? (query => query
        .Include(p => p.Position)
        .Include(p => p.Stats)
          .ThenInclude(s => s.Season)),
      enableTracking,
      cancellationToken);

    int? preferredSeasonId = await ResolveStatsSeasonIdAsync(player.Category, cancellationToken);

    decimal? currentUserScore = null;

    if (currentUserId.HasValue)
    {
      PlayerRating? rating = await _playerRatingRepository.GetAsync(
        predicate: r => r.PlayerId == id && r.UserId == currentUserId.Value,
        enableTracking: false,
        cancellationToken: cancellationToken);

      currentUserScore = rating?.Score;
    }

    PlayerResponseDto response = (await MapPlayersAsync(
      [player],
      cancellationToken,
      preferredSeasonId))[0]
      with
    { CurrentUserScore = currentUserScore };

    return new ReturnModel<PlayerResponseDto>()
    {
      Success = true,
      Message = "Oyuncu başarılı bir şekilde getirildi.",
      Data = response,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<CursorPagedResponse<PlayerResponseDto>>> GetTopValuedPlayersAsync(
    int count,
    decimal? lastValueCursor = null,
    int? lastIdCursor = null,
    Func<IQueryable<Player>, IQueryable<Player>>? include = null,
    bool enableTracking = false,
    bool withDeleted = false,
    CancellationToken cancellationToken = default)
  {
    int? currentSeasonId = await ResolveCurrentSeasonIdAsync(cancellationToken);

    List<Player> players = await _playerRepository.GetTopValuedPlayersAsync(
      count + 1,
      lastValueCursor,
      lastIdCursor,
      include: include ?? BuildDefaultInclude(currentSeasonId),
      enableTracking,
      withDeleted,
      cancellationToken);

    bool hasNextPage = players.Count > count;
    var itemsToReturn = hasNextPage ? players.Take(count).ToList() : players;

    List<PlayerResponseDto> response = await MapPlayersAsync(itemsToReturn, cancellationToken);

    var pagedResponse = new CursorPagedResponse<PlayerResponseDto>
    {
      Items = response,
      NextCursorValue = itemsToReturn.LastOrDefault()?.MarketValue,
      NextCursorId = itemsToReturn.LastOrDefault()?.Id.ToString(),
      HasNextPage = hasNextPage
    };

    return new ReturnModel<CursorPagedResponse<PlayerResponseDto>>()
    {
      Success = true,
      Message = "En değerli oyuncular başarılı bir şekilde getirildi.",
      Data = pagedResponse,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<List<PlayerResponseDto>>> GetMostCommentedPlayersAsync(
    int count,
    Func<IQueryable<Player>, IQueryable<Player>>? include = null,
    bool enableTracking = false,
    bool withDeleted = false,
    CancellationToken cancellationToken = default)
  {
    int? currentSeasonId = await ResolveCurrentSeasonIdAsync(cancellationToken);

    List<Player> players = await _playerRepository.GetMostCommentedPlayersAsync(
      count,
      include: include ?? BuildDefaultInclude(currentSeasonId),
      enableTracking,
      withDeleted,
      cancellationToken);

    List<PlayerResponseDto> response = await MapPlayersAsync(players, cancellationToken);

    return new ReturnModel<List<PlayerResponseDto>>()
    {
      Success = true,
      Message = "En çok konuşulan oyuncular başarılı bir şekilde getirildi.",
      Data = response,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<List<PlayerResponseDto>>> GetMostEngagedPlayersAsync(
    int count,
    CancellationToken cancellationToken = default)
  {
    string cacheKey = $"players:most-engaged:{count}";

    if (!_memoryCache.TryGetValue(cacheKey, out List<PlayerResponseDto>? response) || response == null)
    {
      int? currentSeasonId = await ResolveCurrentSeasonIdAsync(cancellationToken);

      List<Player> players = await _playerRepository.GetMostEngagedPlayersAsync(
        count,
        include: BuildDefaultInclude(currentSeasonId),
        enableTracking: false,
        withDeleted: false,
        cancellationToken: cancellationToken);

      response = await MapPlayersAsync(players, cancellationToken);
      _memoryCache.Set(cacheKey, response, SidebarListCacheDuration);
    }

    return new ReturnModel<List<PlayerResponseDto>>()
    {
      Success = true,
      Message = "En çok etkileşim alan oyuncular başarılı bir şekilde getirildi.",
      Data = response,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<List<PlayerResponseDto>>> GetTopRatedPlayersAsync(
    int count,
    Func<IQueryable<Player>, IQueryable<Player>>? include = null,
    bool enableTracking = false,
    bool withDeleted = false,
    CancellationToken cancellationToken = default)
  {
    bool canCache = include == null && !enableTracking && !withDeleted;
    string cacheKey = $"players:top-rated:{count}";

    if (canCache && _memoryCache.TryGetValue(cacheKey, out List<PlayerResponseDto>? cached) && cached != null)
    {
      return new ReturnModel<List<PlayerResponseDto>>()
      {
        Success = true,
        Message = "En yüksek taraftar puanlı oyuncular başarılı bir şekilde getirildi.",
        Data = cached,
        StatusCode = 200
      };
    }

    int? currentSeasonId = await ResolveCurrentSeasonIdAsync(cancellationToken);

    List<Player> players = await _playerRepository.GetTopRatedPlayersAsync(
      count,
      include: include ?? BuildDefaultInclude(currentSeasonId),
      enableTracking,
      withDeleted,
      cancellationToken);

    List<PlayerResponseDto> response = await MapPlayersAsync(players, cancellationToken);

    if (canCache)
    {
      _memoryCache.Set(cacheKey, response, SidebarListCacheDuration);
    }

    return new ReturnModel<List<PlayerResponseDto>>()
    {
      Success = true,
      Message = "En yüksek taraftar puanlı oyuncular başarılı bir şekilde getirildi.",
      Data = response,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<CreatedPlayerResponseDto>> AddAsync(
    CreatePlayerRequest request,
    string userRole,
    CancellationToken cancellationToken = default)
  {
    _businessRules.AdminRoleRequired(userRole);

    var validationResult = await _createValidator.ValidateAsync(request, cancellationToken);

    if (!validationResult.IsValid)
    {
      throw new ValidationException(validationResult.Errors);
    }

    await _businessRules.PlayerCannotBeDuplicatedAsync(request.Name, request.DateOfBirth, cancellationToken);
    await _businessRules.ShirtNumberMustBeUniqueAmongCurrentAsync(
      request.ShirtNumber,
      request.Category,
      cancellationToken);

    Player player = _mapper.CreateToEntity(request);

    if (request.ImageFile != null)
    {
      player.ImageUrl = await FileHelper.SaveImageToDisk(request.ImageFile, "players", request.Name, cancellationToken);
    }

    await _playerRepository.AddAsync(player, cancellationToken);
    await _unitOfWork.SaveChangesAsync(cancellationToken);

    CreatedPlayerResponseDto response = _mapper.EntityToCreatedResponseDto(player);

    return new ReturnModel<CreatedPlayerResponseDto>()
    {
      Success = true,
      Message = "Oyuncu başarılı bir şekilde eklendi.",
      Data = response,
      StatusCode = 201
    };
  }

  public async Task<ReturnModel<NoData>> UpdateAsync(
    UpdatePlayerRequest request,
    string userRole,
    CancellationToken cancellationToken = default)
  {
    _businessRules.AdminRoleRequired(userRole);

    var validationResult = await _updateValidator.ValidateAsync(request, cancellationToken);

    if (!validationResult.IsValid)
    {
      throw new ValidationException(validationResult.Errors);
    }

    await _businessRules.PlayerCannotBeDuplicatedWhenUpdatedAsync(request.Id, request.Name, request.DateOfBirth, cancellationToken);
    await _businessRules.ShirtNumberMustBeUniqueAmongCurrentWhenUpdatedAsync(
      request.Id,
      request.ShirtNumber,
      request.Category,
      cancellationToken);

    Player player = await _businessRules.GetPlayerIfExistAsync(request.Id, enableTracking: true, cancellationToken: cancellationToken);

    player.ImageUrl = await FileHelper.ReplaceImageOnDisk(
      request.ImageFile, player.ImageUrl, "players", request.Name, cancellationToken);

    _mapper.UpdateEntityFromRequest(request, player);

    _playerRepository.Update(player);
    await _unitOfWork.SaveChangesAsync(cancellationToken);

    return new ReturnModel<NoData>()
    {
      Success = true,
      Message = "Oyuncu başarılı bir şekilde güncellendi.",
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<NoData>> RemoveAsync(
    int id,
    string userRole,
    CancellationToken cancellationToken = default)
  {
    _businessRules.AdminRoleRequired(userRole);

    Player player = await _businessRules.GetPlayerIfExistAsync(id, enableTracking: true, cancellationToken: cancellationToken);

    FileHelper.DeleteImageFromDisk(player.ImageUrl);

    _playerRepository.Delete(player);
    await _unitOfWork.SaveChangesAsync(cancellationToken);

    return new ReturnModel<NoData>()
    {
      Success = true,
      Message = "Oyuncu başarılı bir şekilde silindi.",
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<PlayerRatingResponseDto>> RateAsync(
    int playerId,
    RatePlayerRequest request,
    Guid currentUserId,
    CancellationToken cancellationToken = default)
  {
    var validationResult = await _rateValidator.ValidateAsync(request, cancellationToken);

    if (!validationResult.IsValid)
    {
      throw new ValidationException(validationResult.Errors);
    }

    _businessRules.ScoreMustBeValid(request.Score);

    await _businessRules.GetPlayerIfExistAsync(
      playerId,
      enableTracking: false,
      cancellationToken: cancellationToken);

    (decimal averageRating, int ratingCount) = await _unitOfWork.ExecuteInTransactionWithUniqueRetryAsync(async ct =>
    {
      PlayerRating? existingRating = await _playerRatingRepository.GetAsync(
        predicate: r => r.PlayerId == playerId && r.UserId == currentUserId,
        enableTracking: true,
        cancellationToken: ct);

      if (existingRating == null)
      {
        await _playerRatingRepository.AddAsync(
          new PlayerRating
          {
            PlayerId = playerId,
            UserId = currentUserId,
            Score = request.Score
          },
          ct);
      }
      else
      {
        existingRating.Score = request.Score;
        _playerRatingRepository.Update(existingRating);
      }

      await _unitOfWork.SaveChangesAsync(ct);

      return await RecalculatePlayerRatingAsync(playerId, ct);
    }, cancellationToken);

    return new ReturnModel<PlayerRatingResponseDto>()
    {
      Success = true,
      Message = "Taraftar puanı başarılı bir şekilde kaydedildi.",
      Data = new PlayerRatingResponseDto(
        playerId,
        request.Score,
        averageRating,
        ratingCount),
      StatusCode = 200
    };
  }

  private async Task<(decimal AverageRating, int RatingCount)> RecalculatePlayerRatingAsync(
    int playerId,
    CancellationToken cancellationToken)
  {
    var summary = await _playerRatingRepository
      .Query(enableTracking: false)
      .Where(r => r.PlayerId == playerId)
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

    await _playerRepository
      .Query(enableTracking: false)
      .Where(p => p.Id == playerId)
      .ExecuteUpdateAsync(
        setters => setters
          .SetProperty(p => p.RatingCount, ratingCount)
          .SetProperty(p => p.AverageRating, averageRating),
        cancellationToken);

    return (averageRating, ratingCount);
  }

  private async Task<int?> ResolveCurrentSeasonIdAsync(CancellationToken cancellationToken)
  {
    if (_memoryCache.TryGetValue(CurrentSeasonIdCacheKey, out int? cachedSeasonId))
    {
      return cachedSeasonId;
    }

    int? resolvedSeasonId;

    Season? active = await _seasonRepository.GetAsync(
      predicate: s => s.IsActive,
      enableTracking: false,
      cancellationToken: cancellationToken);

    if (active != null)
    {
      resolvedSeasonId = active.Id;
    }
    else
    {
      DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);

      Season? current = await _seasonRepository.GetAsync(
        predicate: s => s.StartDate <= today && s.EndDate >= today,
        enableTracking: false,
        cancellationToken: cancellationToken);

      if (current != null)
      {
        resolvedSeasonId = current.Id;
      }
      else
      {
        List<Season> seasons = await _seasonRepository.GetAllAsync(
          orderBy: query => query.OrderByDescending(s => s.EndDate),
          enableTracking: false,
          cancellationToken: cancellationToken);

        resolvedSeasonId = seasons.FirstOrDefault()?.Id;
      }
    }

    _memoryCache.Set(CurrentSeasonIdCacheKey, resolvedSeasonId, SeasonIdCacheDuration);
    return resolvedSeasonId;
  }

  private async Task<int?> ResolveStatsSeasonIdAsync(
    PlayerCategory? category,
    CancellationToken cancellationToken)
  {
    if (category == PlayerCategory.Legend)
    {
      if (_memoryCache.TryGetValue(LegendSeasonIdCacheKey, out int? cachedLegendSeasonId))
      {
        return cachedLegendSeasonId;
      }

      Season? kariyer = await _seasonRepository.GetAsync(
        predicate: s => s.Name == "Kariyer",
        enableTracking: false,
        cancellationToken: cancellationToken);

      int? legendSeasonId = kariyer?.Id;
      _memoryCache.Set(LegendSeasonIdCacheKey, legendSeasonId, SeasonIdCacheDuration);
      return legendSeasonId;
    }

    return await ResolveCurrentSeasonIdAsync(cancellationToken);
  }

  private static Func<IQueryable<Player>, IQueryable<Player>> BuildDefaultInclude(int? currentSeasonId)
  {
    if (currentSeasonId.HasValue)
    {
      int seasonId = currentSeasonId.Value;

      return query => query
        .Include(p => p.Position)
        .Include(p => p.Stats.Where(s => s.SeasonId == seasonId))
          .ThenInclude(s => s.Season);
    }

    return query => query.Include(p => p.Position);
  }

  private static Expression<Func<Player, bool>> BuildListFilter(PlayerListQueryRequest query)
  {
    string? search = query.Search?.Trim();
    PositionZone? zone = PlayerPositionGroups.GetZone(query.PositionGroup);
    PlayerCategory category = query.Category;

    return player =>
      player.IsActive &&
      player.Category == category &&
      (string.IsNullOrEmpty(search) ||
        player.Name.Contains(search) ||
        (player.ShirtNumber.HasValue && player.ShirtNumber.Value.ToString().Contains(search))) &&
      (!zone.HasValue || player.Position.Zone == zone.Value);
  }

  private static Expression<Func<Player, bool>> BuildAdminListFilter(
    PlayerAdminListQueryRequest query)
  {
    string? search = query.Search?.Trim();
    PositionZone? zone = PlayerPositionGroups.GetZone(query.PositionGroup);
    bool? isActive = query.IsActive;
    PlayerCategory? category = query.Category;

    return player =>
      (!isActive.HasValue || player.IsActive == isActive.Value) &&
      (!category.HasValue || player.Category == category.Value) &&
      (string.IsNullOrEmpty(search) ||
        player.Name.Contains(search) ||
        (player.ShirtNumber.HasValue && player.ShirtNumber.Value.ToString().Contains(search))) &&
      (!zone.HasValue || player.Position.Zone == zone.Value);
  }

  private static Func<IQueryable<Player>, IOrderedQueryable<Player>> BuildListOrderBy(
    string? sort,
    int? currentSeasonId)
  {
    string normalized = sort?.Trim().ToLowerInvariant() ?? PlayerSortOptions.ValueDesc;

    return normalized switch
    {
      PlayerSortOptions.RatingDesc => query => query
        .OrderByDescending(p => p.AverageRating)
        .ThenByDescending(p => p.RatingCount)
        .ThenBy(p => p.Name),
      PlayerSortOptions.NumberAsc => query => query
        .OrderBy(p => p.ShirtNumber == null)
        .ThenBy(p => p.ShirtNumber)
        .ThenBy(p => p.Name),
      PlayerSortOptions.AppsDesc when currentSeasonId.HasValue => query => query
        .OrderByDescending(p => p.Stats
          .Where(s => s.SeasonId == currentSeasonId.Value)
          .Select(s => (int?)s.Appearances)
          .FirstOrDefault() ?? 0)
        .ThenBy(p => p.Name),
      PlayerSortOptions.AppsDesc => query => query.OrderBy(p => p.Name),
      _ => query => query
        .OrderByDescending(p => p.MarketValue ?? 0m)
        .ThenBy(p => p.Name)
    };
  }

  private async Task<List<PlayerResponseDto>> MapPlayersAsync(
    List<Player> players,
    CancellationToken cancellationToken,
    int? preferredSeasonId = null)
  {
    if (players.Count == 0)
    {
      return [];
    }

    List<int> playerIds = players.Select(p => p.Id).ToList();

    Dictionary<int, int> commentCounts = await _playerRepository
      .Query(enableTracking: false)
      .Where(p => playerIds.Contains(p.Id))
      .Select(p => new { p.Id, Count = p.Comments.Count })
      .ToDictionaryAsync(x => x.Id, x => x.Count, cancellationToken);

    return players.Select(player =>
    {
      PlayerResponseDto mapped = _mapper.EntityToResponseDto(player);
      PlayerSeasonStatsDto? seasonStats = null;
      PlayerStats? stats = PickSeasonStats(player, preferredSeasonId);

      if (stats != null)
      {
        seasonStats = new PlayerSeasonStatsDto(
          stats.Appearances,
          stats.Goals,
          stats.Assists,
          stats.CleanSheets,
          stats.YellowCards,
          stats.RedCards,
          stats.GoalsConceded,
          stats.Team,
          stats.Season?.Name ?? string.Empty);
      }

      return mapped with
      {
        CommentCount = commentCounts.GetValueOrDefault(player.Id),
        CurrentSeasonStats = seasonStats,
        PositionAbbreviation = player.Position?.Abbreviation ?? mapped.PositionAbbreviation,
        PositionZone = player.Position?.Zone ?? mapped.PositionZone
      };
    }).ToList();
  }

  private static PlayerStats? PickSeasonStats(Player player, int? preferredSeasonId)
  {
    if (preferredSeasonId.HasValue)
    {
      PlayerStats? preferred = player.Stats.FirstOrDefault(s => s.SeasonId == preferredSeasonId.Value);

      if (preferred != null)
      {
        return preferred;
      }
    }

    if (player.Category == PlayerCategory.Legend)
    {
      PlayerStats? kariyer = player.Stats.FirstOrDefault(
        s => s.Season != null && s.Season.Name == "Kariyer");

      if (kariyer != null)
      {
        return kariyer;
      }
    }

    return player.Stats.FirstOrDefault();
  }
}
