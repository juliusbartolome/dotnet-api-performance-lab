using DotNetApiPerformanceLab.Api.Common.Metrics;

namespace DotNetApiPerformanceLab.Api.Common.Middleware;

public sealed class RequestMetricsMiddleware(RequestDelegate next, ILogger<RequestMetricsMiddleware> logger)
{
    public async Task Invoke(HttpContext context)
    {
        RequestDbMetrics.Reset();
        await next(context);

        var (queryCount, totalDbMs) = RequestDbMetrics.Snapshot();
        context.Response.Headers["X-Sql-Query-Count"] = queryCount.ToString();
        context.Response.Headers["X-Sql-Db-Time-Ms"] = totalDbMs.ToString("F2");

        logger.LogInformation(
            "Request DB metrics {Method} {Path} QueryCount={QueryCount} DbTimeMs={DbTimeMs}",
            context.Request.Method,
            context.Request.Path,
            queryCount,
            totalDbMs);
    }
}
