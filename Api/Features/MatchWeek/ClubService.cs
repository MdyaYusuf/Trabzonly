using Api.Core.Responses;
using Microsoft.Extensions.Caching.Memory;

namespace Api.Features.MatchWeek;

public class ClubService(
  IClubRepository _clubRepository,
  IMemoryCache _memoryCache) : IClubService
{
  private const string AllClubsCacheKey = "matchweek:clubs:all";
  private static readonly TimeSpan AllClubsCacheDuration = TimeSpan.FromMinutes(15);

  public async Task<ReturnModel<List<ClubResponseDto>>> GetAllAsync(
    CancellationToken cancellationToken = default)
  {
    if (!_memoryCache.TryGetValue(AllClubsCacheKey, out List<ClubResponseDto>? response) || response == null)
    {
      List<Club> clubs = await _clubRepository.GetAllAsync(
        orderBy: query => query
          .OrderByDescending(c => c.IsTrabzonspor)
          .ThenBy(c => c.Name),
        enableTracking: false,
        cancellationToken: cancellationToken);

      response = clubs
        .Select(MapToResponse)
        .ToList();

      _memoryCache.Set(AllClubsCacheKey, response, AllClubsCacheDuration);
    }

    return new ReturnModel<List<ClubResponseDto>>()
    {
      Success = true,
      Message = "Kulüp listesi başarılı bir şekilde getirildi.",
      Data = response,
      StatusCode = 200
    };
  }

  private static ClubResponseDto MapToResponse(Club club)
  {
    return new ClubResponseDto(
      club.Id,
      club.Name,
      club.ShortName,
      club.IsTrabzonspor);
  }
}
