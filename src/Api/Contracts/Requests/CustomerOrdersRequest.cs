namespace DotNetApiPerformanceLab.Api.Contracts.Requests;

public sealed class CustomerOrdersRequest
{
    public DateTime? From { get; init; }
    public DateTime? To { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 25;

    public int GetSafePage() => Page < 1 ? 1 : Page;
    public int GetSafePageSize() => Math.Clamp(PageSize, 1, 200);
}
