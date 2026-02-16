using DotNetApiPerformanceLab.Api.Contracts.Dtos;
using DotNetApiPerformanceLab.Api.Contracts.Requests;
using DotNetApiPerformanceLab.Api.Data;
using DotNetApiPerformanceLab.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DotNetApiPerformanceLab.Api.Services.Baseline;

public sealed class BaselineOrderQueryService(AppDbContext dbContext) : IBaselineOrderQueryService
{
    public async Task<OrderDetailsDto?> GetOrderByIdAsync(int id, CancellationToken cancellationToken)
    {
        var order = await dbContext.Orders
            .Include(x => x.Customer)
            .Include(x => x.Items)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (order is null)
        {
            return null;
        }

        var customer = await dbContext.Customers.FirstAsync(x => x.Id == order.CustomerId, cancellationToken);
        var items = await dbContext.OrderItems.Where(x => x.OrderId == order.Id).ToListAsync(cancellationToken);

        return new OrderDetailsDto(
            order.Id,
            order.Status,
            order.CreatedAt,
            order.TotalAmount,
            new CustomerDto(customer.Id, customer.Name, customer.Email, customer.Region),
            items.Select(x => new OrderItemDto(x.Id, x.ProductSku, x.Quantity, x.UnitPrice, x.Quantity * x.UnitPrice)).ToList());
    }

    public async Task<PagedResult<OrderSummaryDto>> SearchOrdersAsync(OrderSearchRequest request, CancellationToken cancellationToken)
    {
        var safePage = request.GetSafePage();
        var safePageSize = request.GetSafePageSize();

        var query = dbContext.Orders
            .Include(x => x.Customer)
            .Include(x => x.Items)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            var status = request.Status.Trim().ToLower();
            query = query.Where(x => x.Status.ToLower() == status);
        }

        if (!string.IsNullOrWhiteSpace(request.Region))
        {
            var region = request.Region.Trim().ToLower();
            query = query.Where(x => x.Customer.Region.ToLower() == region);
        }

        if (request.From.HasValue)
        {
            var from = request.From.Value.Date;
            query = query.Where(x => x.CreatedAt.Date >= from);
        }

        if (request.To.HasValue)
        {
            var to = request.To.Value.Date;
            query = query.Where(x => x.CreatedAt.Date <= to);
        }

        if (request.MinTotal.HasValue)
        {
            query = query.Where(x => x.TotalAmount >= request.MinTotal.Value);
        }

        if (request.MaxTotal.HasValue)
        {
            query = query.Where(x => x.TotalAmount <= request.MaxTotal.Value);
        }

        if (!string.IsNullOrWhiteSpace(request.Q))
        {
            var q = request.Q.Trim();
            query = query.Where(x =>
                EF.Functions.Like(x.Customer.Name, $"%{q}%") ||
                EF.Functions.Like(x.Customer.Email, $"%{q}%") ||
                EF.Functions.Like(x.Status, $"%{q}%"));
        }

        var total = await query.CountAsync(cancellationToken);

        var orders = await query
            .OrderBy(x => x.Customer.Name)
            .ThenByDescending(x => x.CreatedAt)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .ToListAsync(cancellationToken);

        var results = new List<OrderSummaryDto>(orders.Count);

        foreach (var order in orders)
        {
            var customer = await dbContext.Customers.FirstAsync(x => x.Id == order.CustomerId, cancellationToken);
            var itemCount = await dbContext.OrderItems.CountAsync(x => x.OrderId == order.Id, cancellationToken);

            results.Add(new OrderSummaryDto(
                order.Id,
                order.Status,
                order.CreatedAt,
                order.TotalAmount,
                customer.Id,
                customer.Name,
                customer.Email,
                customer.Region,
                itemCount));
        }

        return PagedResult<OrderSummaryDto>.Create(results, safePage, safePageSize, total);
    }

    public async Task<PagedResult<OrderSummaryDto>> GetCustomerOrdersAsync(
        int customerId,
        CustomerOrdersRequest request,
        CancellationToken cancellationToken)
    {
        var safePage = request.GetSafePage();
        var safePageSize = request.GetSafePageSize();

        var query = dbContext.Orders
            .Include(x => x.Customer)
            .Include(x => x.Items)
            .Where(x => x.CustomerId == customerId)
            .AsQueryable();

        if (request.From.HasValue)
        {
            var from = request.From.Value.Date;
            query = query.Where(x => x.CreatedAt.Date >= from);
        }

        if (request.To.HasValue)
        {
            var to = request.To.Value.Date;
            query = query.Where(x => x.CreatedAt.Date <= to);
        }

        var total = await query.CountAsync(cancellationToken);
        var orders = await query
            .OrderByDescending(x => x.CreatedAt)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .ToListAsync(cancellationToken);

        var customer = await dbContext.Customers.FirstOrDefaultAsync(x => x.Id == customerId, cancellationToken);
        if (customer is null)
        {
            return PagedResult<OrderSummaryDto>.Create(Array.Empty<OrderSummaryDto>(), safePage, safePageSize, 0);
        }

        var rows = new List<OrderSummaryDto>(orders.Count);

        foreach (var order in orders)
        {
            var itemCount = await dbContext.OrderItems.CountAsync(x => x.OrderId == order.Id, cancellationToken);
            rows.Add(new OrderSummaryDto(
                order.Id,
                order.Status,
                order.CreatedAt,
                order.TotalAmount,
                customer.Id,
                customer.Name,
                customer.Email,
                customer.Region,
                itemCount));
        }

        return PagedResult<OrderSummaryDto>.Create(rows, safePage, safePageSize, total);
    }

    public async Task<bool> UpdateOrderStatusAsync(int orderId, string status, CancellationToken cancellationToken)
    {
        var order = await dbContext.Orders.FirstOrDefaultAsync(x => x.Id == orderId, cancellationToken);
        if (order is null)
        {
            return false;
        }

        order.Status = status.Trim();
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }
}
