using DotNetApiPerformanceLab.Api.Common.Metrics;

namespace DotNetApiPerformanceLab.Api.Common.Middleware;

public sealed class RequestMetricsMiddleware(RequestDelegate next, ILogger<RequestMetricsMiddleware> logger)
{
    public async Task Invoke(HttpContext context)
    {
        RequestDbMetrics.Reset();

        context.Response.OnStarting(static state =>
        {
            var httpContext = (HttpContext)state;
            var (queryCount, totalDbMs) = RequestDbMetrics.Snapshot();

            httpContext.Response.Headers["X-Sql-Query-Count"] = queryCount.ToString();
            httpContext.Response.Headers["X-Sql-Db-Time-Ms"] = totalDbMs.ToString("F2");

            return Task.CompletedTask;
        }, context);

        await next(context);

        var (queryCount, totalDbMs) = RequestDbMetrics.Snapshot();

        logger.LogInformation(
            "Request DB metrics {Method} {Path} QueryCount={QueryCount} DbTimeMs={DbTimeMs}",
            context.Request.Method,
            context.Request.Path,
            queryCount,
            totalDbMs);
    }
}
