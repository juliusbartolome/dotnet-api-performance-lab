namespace DotNetApiPerformanceLab.Api.Contracts.Requests;

public sealed class OrderSearchRequest
{
    public string? Status { get; init; }
    public string? Region { get; init; }
    public DateTime? From { get; init; }
    public DateTime? To { get; init; }
    public decimal? MinTotal { get; init; }
    public decimal? MaxTotal { get; init; }
    public string? Q { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 25;

    public int GetSafePage() => Page < 1 ? 1 : Page;
    public int GetSafePageSize() => Math.Clamp(PageSize, 1, 200);
}
