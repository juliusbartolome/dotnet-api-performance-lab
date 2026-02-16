using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace DotNetApiPerformanceLab.Api.Common.HealthChecks;

public sealed class SqlServerHealthCheck(IServiceScopeFactory scopeFactory) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        using var scope = scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<DotNetApiPerformanceLab.Api.Data.AppDbContext>();
        var canConnect = await dbContext.Database.CanConnectAsync(cancellationToken);
        return canConnect
            ? HealthCheckResult.Healthy("SQL Server reachable")
            : HealthCheckResult.Unhealthy("SQL Server not reachable");
    }
}
