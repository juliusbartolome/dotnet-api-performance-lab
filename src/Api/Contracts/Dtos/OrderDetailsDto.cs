namespace DotNetApiPerformanceLab.Api.Contracts.Dtos;

public sealed record OrderDetailsDto(
    int Id,
    string Status,
    DateTime CreatedAt,
    decimal TotalAmount,
    CustomerDto Customer,
    IReadOnlyList<OrderItemDto> Items);
