using DotNetApiPerformanceLab.Api.Contracts.Dtos;
using DotNetApiPerformanceLab.Api.Contracts.Requests;

namespace DotNetApiPerformanceLab.Api.Services.Interfaces;

public interface IOrderQueryService
{
    Task<OrderDetailsDto?> GetOrderByIdAsync(int id, CancellationToken cancellationToken);
    Task<PagedResult<OrderSummaryDto>> SearchOrdersAsync(OrderSearchRequest request, CancellationToken cancellationToken);
    Task<PagedResult<OrderSummaryDto>> GetCustomerOrdersAsync(int customerId, CustomerOrdersRequest request, CancellationToken cancellationToken);
    Task<bool> UpdateOrderStatusAsync(int orderId, string status, CancellationToken cancellationToken);
}
