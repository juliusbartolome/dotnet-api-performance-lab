using DotNetApiPerformanceLab.Api.Common.Caching;
using DotNetApiPerformanceLab.Api.Contracts.Dtos;
using DotNetApiPerformanceLab.Api.Contracts.Requests;
using DotNetApiPerformanceLab.Api.Data;
using DotNetApiPerformanceLab.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DotNetApiPerformanceLab.Api.Services.Optimized;

public sealed class OptimizedOrderQueryService(AppDbContext dbContext, OrderCacheService cacheService) : IOptimizedOrderQueryService
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(90);

    public async Task<OrderDetailsDto?> GetOrderByIdAsync(int id, CancellationToken cancellationToken)
    {
        var cacheKey = CacheKeys.OrderById(id);
        var cached = await cacheService.GetAsync<OrderDetailsDto>(cacheKey, cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        var order = await dbContext.Orders
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new OrderDetailsDto(
                x.Id,
                x.Status,
                x.CreatedAt,
                x.TotalAmount,
                new CustomerDto(x.Customer.Id, x.Customer.Name, x.Customer.Email, x.Customer.Region),
                x.Items
                    .OrderBy(i => i.Id)
                    .Select(i => new OrderItemDto(i.Id, i.ProductSku, i.Quantity, i.UnitPrice, i.Quantity * i.UnitPrice))
                    .ToList()))
            .FirstOrDefaultAsync(cancellationToken);

        if (order is not null)
        {
            await cacheService.SetAsync(cacheKey, order, CacheTtl, cancellationToken);
        }

        return order;
    }

    public async Task<PagedResult<OrderSummaryDto>> SearchOrdersAsync(OrderSearchRequest request, CancellationToken cancellationToken)
    {
        var version = await cacheService.GetSearchVersionAsync(cancellationToken);
        var cacheKey = CacheKeys.OrderSearch(request, version);
        var cached = await cacheService.GetAsync<PagedResult<OrderSummaryDto>>(cacheKey, cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        var safePage = request.GetSafePage();
        var safePageSize = request.GetSafePageSize();

        var query = dbContext.Orders.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            var status = request.Status.Trim();
            query = query.Where(x => x.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(request.Region))
        {
            var region = request.Region.Trim();
            query = query.Where(x => x.Customer.Region == region);
        }

        if (request.From.HasValue)
        {
            var from = DateTime.SpecifyKind(request.From.Value, DateTimeKind.Utc);
            query = query.Where(x => x.CreatedAt >= from);
        }

        if (request.To.HasValue)
        {
            var exclusiveTo = DateTime.SpecifyKind(request.To.Value.Date.AddDays(1), DateTimeKind.Utc);
            query = query.Where(x => x.CreatedAt < exclusiveTo);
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
            if (int.TryParse(q, out var orderId))
            {
                query = query.Where(x =>
                    x.Id == orderId ||
                    x.Customer.Name.StartsWith(q) ||
                    x.Customer.Email.StartsWith(q));
            }
            else
            {
                query = query.Where(x =>
                    x.Customer.Name.StartsWith(q) ||
                    x.Customer.Email.StartsWith(q));
            }
        }

        var total = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.Id)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .Select(x => new OrderSummaryDto(
                x.Id,
                x.Status,
                x.CreatedAt,
                x.TotalAmount,
                x.CustomerId,
                x.Customer.Name,
                x.Customer.Email,
                x.Customer.Region,
                x.Items.Count))
            .ToListAsync(cancellationToken);

        var paged = PagedResult<OrderSummaryDto>.Create(items, safePage, safePageSize, total);
        await cacheService.SetAsync(cacheKey, paged, CacheTtl, cancellationToken);
        return paged;
    }

    public async Task<PagedResult<OrderSummaryDto>> GetCustomerOrdersAsync(
        int customerId,
        CustomerOrdersRequest request,
        CancellationToken cancellationToken)
    {
        var safePage = request.GetSafePage();
        var safePageSize = request.GetSafePageSize();

        var query = dbContext.Orders
            .AsNoTracking()
            .Where(x => x.CustomerId == customerId);

        if (request.From.HasValue)
        {
            var from = DateTime.SpecifyKind(request.From.Value, DateTimeKind.Utc);
            query = query.Where(x => x.CreatedAt >= from);
        }

        if (request.To.HasValue)
        {
            var exclusiveTo = DateTime.SpecifyKind(request.To.Value.Date.AddDays(1), DateTimeKind.Utc);
            query = query.Where(x => x.CreatedAt < exclusiveTo);
        }

        var total = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.Id)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .Select(x => new OrderSummaryDto(
                x.Id,
                x.Status,
                x.CreatedAt,
                x.TotalAmount,
                x.CustomerId,
                x.Customer.Name,
                x.Customer.Email,
                x.Customer.Region,
                x.Items.Count))
            .ToListAsync(cancellationToken);

        return PagedResult<OrderSummaryDto>.Create(items, safePage, safePageSize, total);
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

        await cacheService.InvalidateOrderAsync(orderId, cancellationToken);
        await cacheService.BumpSearchVersionAsync(cancellationToken);

        return true;
    }
}
