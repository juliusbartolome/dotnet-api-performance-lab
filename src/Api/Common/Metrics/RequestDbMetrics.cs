using System.Diagnostics;

namespace DotNetApiPerformanceLab.Api.Common.Metrics;

public static class RequestDbMetrics
{
    private static readonly AsyncLocal<RequestDbMetricsState?> State = new();

    public static void Reset()
    {
        State.Value = new RequestDbMetricsState();
    }

    public static void IncrementQuery()
    {
        var state = Ensure();
        Interlocked.Increment(ref state.QueryCount);
    }

    public static void AddDuration(TimeSpan duration)
    {
        var state = Ensure();
        state.DbElapsed += duration;
    }

    public static (int QueryCount, double TotalDbMs) Snapshot()
    {
        var state = State.Value;
        if (state is null)
        {
            return (0, 0);
        }

        return (state.QueryCount, state.DbElapsed.TotalMilliseconds);
    }

    private static RequestDbMetricsState Ensure()
    {
        var state = State.Value;
        if (state is not null)
        {
            return state;
        }

        state = new RequestDbMetricsState();
        State.Value = state;
        return state;
    }

    private sealed class RequestDbMetricsState
    {
        public int QueryCount;
        public TimeSpan DbElapsed;
    }
}
