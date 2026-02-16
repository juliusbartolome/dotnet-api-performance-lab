namespace DotNetApiPerformanceLab.Api.Contracts.Dtos;

public sealed record OrderSummaryDto(
    int Id,
    string Status,
    DateTime CreatedAt,
    decimal TotalAmount,
    int CustomerId,
    string CustomerName,
    string CustomerEmail,
    string Region,
    int ItemCount);
