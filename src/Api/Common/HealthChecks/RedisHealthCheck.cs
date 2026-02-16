using Microsoft.Extensions.Diagnostics.HealthChecks;
using StackExchange.Redis;

namespace DotNetApiPerformanceLab.Api.Common.HealthChecks;

public sealed class RedisHealthCheck(IConnectionMultiplexer connectionMultiplexer) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var latency = await connectionMultiplexer.GetDatabase().PingAsync();
            return HealthCheckResult.Healthy($"Redis reachable ({latency.TotalMilliseconds:F0}ms ping)");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Redis not reachable", ex);
        }
    }
}
