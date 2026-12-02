using Api.Core.Responses;
using Microsoft.Extensions.Caching.Memory;

namespace Api.Features.Metrics;

public class MetricsService(
  IMetricsRepository _metricsRepository,
  MetricsMapper _mapper,
  IMemoryCache _memoryCache) : IMetricsService
{
  private const string ShellMetricsCacheKey = "metrics:shell";
  private static readonly TimeSpan ShellMetricsCacheDuration = TimeSpan.FromSeconds(60);

  public async Task<ReturnModel<ShellMetricsDto>> GetShellMetricsAsync(
    CancellationToken cancellationToken = default)
  {
    if (!_memoryCache.TryGetValue(ShellMetricsCacheKey, out ShellMetricsDto? response) || response == null)
    {
      ShellMetricsCounts counts = await _metricsRepository.GetShellCountsAsync(cancellationToken);
      response = _mapper.CountsToShellDto(counts);
      _memoryCache.Set(ShellMetricsCacheKey, response, ShellMetricsCacheDuration);
    }

    return new ReturnModel<ShellMetricsDto>()
    {
      Success = true,
      StatusCode = 200,
      Message = "Topluluk metrikleri getirildi.",
      Data = response
    };
  }
}
