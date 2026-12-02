using System.Linq.Expressions;
using Api.Core.Repositories;
using Api.Core.Responses;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Api.Features.Seasons;

public class SeasonService(
  ISeasonRepository _seasonRepository,
  SeasonMapper _mapper,
  SeasonBusinessRules _businessRules,
  IUnitOfWork _unitOfWork,
  IValidator<CreateSeasonRequest> _createValidator,
  IValidator<UpdateSeasonRequest> _updateValidator,
  IValidator<UpdateDisplayedFixtureWeekRequest> _updateDisplayedFixtureWeekValidator) : ISeasonService
{
  public async Task<ReturnModel<PagedResponse<SeasonResponseDto>>> GetAllAsync(
    Expression<Func<Season, bool>>? filter = null,
    Func<IQueryable<Season>, IQueryable<Season>>? include = null,
    Func<IQueryable<Season>, IOrderedQueryable<Season>>? orderBy = null,
    int pageNumber = 1,
    int pageSize = 10,
    bool enableTracking = false,
    bool withDeleted = false,
    CancellationToken cancellationToken = default)
  {
    var (seasons, totalCount) = await _seasonRepository.GetPagedListAsync(
      pageNumber,
      pageSize,
      filter,
      include,
      orderBy: orderBy ?? (query => query.OrderByDescending(s => s.StartDate)),
      enableTracking,
      withDeleted,
      cancellationToken);

    List<SeasonResponseDto> responseDtos = _mapper.EntityToResponseDtoList(seasons);
    var pagedResponse = new PagedResponse<SeasonResponseDto>(responseDtos, totalCount, pageNumber, pageSize);

    return new ReturnModel<PagedResponse<SeasonResponseDto>>()
    {
      Success = true,
      Message = "Sezon listesi başarılı bir şekilde getirildi.",
      Data = pagedResponse,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<PagedResponse<SeasonResponseDto>>> GetAdminListAsync(
    SeasonAdminListQueryRequest query,
    CancellationToken cancellationToken = default)
  {
    int pageNumber = query.PageNumber < 1 ? 1 : query.PageNumber;
    int pageSize = query.PageSize < 1 ? 10 : Math.Min(query.PageSize, 50);

    return await GetAllAsync(
      filter: BuildAdminListFilter(query),
      orderBy: BuildAdminListOrderBy(query.Sort),
      pageNumber: pageNumber,
      pageSize: pageSize,
      cancellationToken: cancellationToken);
  }

  public async Task<ReturnModel<SeasonAdminSummaryDto>> GetAdminSummaryAsync(
    CancellationToken cancellationToken = default)
  {
    var summary = await _seasonRepository.Query(enableTracking: false)
      .GroupBy(_ => 1)
      .Select(g => new
      {
        TotalCount = g.Count(),
        ActiveCount = g.Count(s => s.IsActive)
      })
      .SingleOrDefaultAsync(cancellationToken);

    int totalCount = summary?.TotalCount ?? 0;
    int activeCount = summary?.ActiveCount ?? 0;
    int inactiveCount = totalCount - activeCount;

    return new ReturnModel<SeasonAdminSummaryDto>()
    {
      Success = true,
      Message = "Sezon yönetim özeti başarılı bir şekilde getirildi.",
      Data = new SeasonAdminSummaryDto(
        TotalCount: totalCount,
        ActiveCount: activeCount,
        InactiveCount: inactiveCount),
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<SeasonResponseDto>> GetByIdAsync(
    int id,
    Func<IQueryable<Season>, IQueryable<Season>>? include = null,
    bool enableTracking = false,
    CancellationToken cancellationToken = default)
  {
    Season season = await _businessRules.GetSeasonIfExistAsync(
      id,
      include,
      enableTracking,
      cancellationToken);

    SeasonResponseDto response = _mapper.EntityToResponseDto(season);

    return new ReturnModel<SeasonResponseDto>()
    {
      Success = true,
      Message = "Sezon başarılı bir şekilde getirildi.",
      Data = response,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<SeasonResponseDto>> GetActiveAsync(
    CancellationToken cancellationToken = default)
  {
    Season? season = await _seasonRepository.GetAsync(
      predicate: s => s.IsActive,
      enableTracking: false,
      cancellationToken: cancellationToken);

    if (season == null)
    {
      throw new Api.Core.Exceptions.NotFoundException("Aktif sezon bulunamadı.");
    }

    SeasonResponseDto response = _mapper.EntityToResponseDto(season);

    return new ReturnModel<SeasonResponseDto>()
    {
      Success = true,
      Message = "Aktif sezon başarılı bir şekilde getirildi.",
      Data = response,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<SeasonResponseDto>> AddAsync(
    CreateSeasonRequest request,
    string userRole,
    CancellationToken cancellationToken = default)
  {
    _businessRules.AdminRoleRequired(userRole);

    var validationResult = await _createValidator.ValidateAsync(request, cancellationToken);

    if (!validationResult.IsValid)
    {
      throw new ValidationException(validationResult.Errors);
    }

    await _businessRules.SeasonNameCannotBeDuplicatedAsync(request.Name, cancellationToken);
    await _businessRules.SeasonDatesCannotOverlapAsync(request.StartDate, request.EndDate, null, cancellationToken);

    bool isFirstSeason = await _businessRules.IsFirstSeasonAsync(cancellationToken);
    bool isActive = isFirstSeason || request.IsActive;

    if (isActive)
    {
      await DeactivateOtherActiveSeasonsAsync(exceptSeasonId: null, cancellationToken);
    }

    Season season = _mapper.CreateToEntity(request);
    season.IsActive = isActive;

    await _seasonRepository.AddAsync(season, cancellationToken);
    await _unitOfWork.SaveChangesAsync(cancellationToken);

    SeasonResponseDto response = _mapper.EntityToResponseDto(season);

    return new ReturnModel<SeasonResponseDto>()
    {
      Success = true,
      Message = "Sezon başarılı bir şekilde eklendi.",
      Data = response,
      StatusCode = 201
    };
  }

  public async Task<ReturnModel<NoData>> UpdateAsync(
    UpdateSeasonRequest request,
    string userRole,
    CancellationToken cancellationToken = default)
  {
    _businessRules.AdminRoleRequired(userRole);

    var validationResult = await _updateValidator.ValidateAsync(request, cancellationToken);

    if (!validationResult.IsValid)
    {
      throw new ValidationException(validationResult.Errors);
    }

    await _businessRules.SeasonNameCannotBeDuplicatedWhenUpdatedAsync(request.Id, request.Name, cancellationToken);
    await _businessRules.SeasonDatesCannotOverlapAsync(request.StartDate, request.EndDate, request.Id, cancellationToken);

    Season season = await _businessRules.GetSeasonIfExistAsync(request.Id, enableTracking: true, cancellationToken: cancellationToken);

    await _businessRules.LastActiveSeasonCannotBeDeactivatedAsync(
      season,
      request.IsActive,
      cancellationToken);

    if (request.IsActive)
    {
      await DeactivateOtherActiveSeasonsAsync(exceptSeasonId: request.Id, cancellationToken);
    }

    _mapper.UpdateEntityFromRequest(request, season);

    _seasonRepository.Update(season);
    await _unitOfWork.SaveChangesAsync(cancellationToken);

    return new ReturnModel<NoData>()
    {
      Success = true,
      Message = "Sezon başarılı bir şekilde güncellendi.",
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<SeasonResponseDto>> UpdateDisplayedFixtureWeekAsync(
    UpdateDisplayedFixtureWeekRequest request,
    string userRole,
    CancellationToken cancellationToken = default)
  {
    _businessRules.AdminRoleRequired(userRole);

    var validationResult = await _updateDisplayedFixtureWeekValidator.ValidateAsync(
      request,
      cancellationToken);

    if (!validationResult.IsValid)
    {
      throw new ValidationException(validationResult.Errors);
    }

    Season season = await _businessRules.GetSeasonIfExistAsync(
      request.SeasonId,
      enableTracking: true,
      cancellationToken: cancellationToken);

    season.DisplayedFixtureWeek = request.DisplayedFixtureWeek;
    season.UpdatedDate = DateTimeOffset.UtcNow;

    _seasonRepository.Update(season);
    await _unitOfWork.SaveChangesAsync(cancellationToken);

    SeasonResponseDto response = _mapper.EntityToResponseDto(season);

    return new ReturnModel<SeasonResponseDto>()
    {
      Success = true,
      Message = "Gösterilen fikstür haftası başarılı bir şekilde güncellendi.",
      Data = response,
      StatusCode = 200
    };
  }

  public async Task<ReturnModel<NoData>> RemoveAsync(
    int id,
    string userRole,
    CancellationToken cancellationToken = default)
  {
    _businessRules.AdminRoleRequired(userRole);

    Season season = await _businessRules.GetSeasonIfExistAsync(id, enableTracking: true, cancellationToken: cancellationToken);

    _businessRules.ActiveSeasonCannotBeDeleted(season);

    _seasonRepository.Delete(season);
    await _unitOfWork.SaveChangesAsync(cancellationToken);

    return new ReturnModel<NoData>()
    {
      Success = true,
      Message = "Sezon başarılı bir şekilde silindi.",
      StatusCode = 200
    };
  }

  private async Task DeactivateOtherActiveSeasonsAsync(
    int? exceptSeasonId,
    CancellationToken cancellationToken)
  {
    await _seasonRepository.Query()
      .Where(s => s.IsActive && (!exceptSeasonId.HasValue || s.Id != exceptSeasonId.Value))
      .ExecuteUpdateAsync(
        setters => setters.SetProperty(s => s.IsActive, false),
        cancellationToken);
  }

  private static Expression<Func<Season, bool>> BuildAdminListFilter(
    SeasonAdminListQueryRequest query)
  {
    string? search = query.Search?.Trim();
    bool? isActive = query.IsActive;

    return season =>
      (!isActive.HasValue || season.IsActive == isActive.Value) &&
      (string.IsNullOrEmpty(search) || season.Name.Contains(search));
  }

  private static Func<IQueryable<Season>, IOrderedQueryable<Season>> BuildAdminListOrderBy(
    string? sort)
  {
    string normalized = sort?.Trim().ToLowerInvariant() ?? SeasonSortOptions.StartDesc;

    return normalized switch
    {
      SeasonSortOptions.StartAsc => query => query
        .OrderBy(s => s.StartDate)
        .ThenBy(s => s.Name),
      SeasonSortOptions.NameAsc => query => query
        .OrderBy(s => s.Name)
        .ThenByDescending(s => s.StartDate),
      _ => query => query
        .OrderByDescending(s => s.StartDate)
        .ThenBy(s => s.Name)
    };
  }
}
