namespace DotNetApiPerformanceLab.Api.Contracts.Dtos;

public sealed record OrderItemDto(int Id, string ProductSku, int Quantity, decimal UnitPrice, decimal LineTotal);
