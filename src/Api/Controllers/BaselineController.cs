using DotNetApiPerformanceLab.Api.Contracts.Requests;
using DotNetApiPerformanceLab.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace DotNetApiPerformanceLab.Api.Controllers;

[ApiController]
[Route("api/v1/baseline")]
public sealed class BaselineController(IBaselineOrderQueryService baselineOrderQueryService) : ControllerBase
{
    [HttpGet("orders/{id:int}")]
    public async Task<IActionResult> GetOrderById([FromRoute] int id, CancellationToken cancellationToken)
    {
        var item = await baselineOrderQueryService.GetOrderByIdAsync(id, cancellationToken);
        return item is null ? NotFound() : Ok(item);
    }

    [HttpGet("orders/search")]
    public async Task<IActionResult> SearchOrders([FromQuery] OrderSearchRequest request, CancellationToken cancellationToken)
    {
        var result = await baselineOrderQueryService.SearchOrdersAsync(request, cancellationToken);
        return Ok(result);
    }

    [HttpGet("customers/{id:int}/orders")]
    public async Task<IActionResult> GetCustomerOrders(
        [FromRoute] int id,
        [FromQuery] CustomerOrdersRequest request,
        CancellationToken cancellationToken)
    {
        var result = await baselineOrderQueryService.GetCustomerOrdersAsync(id, request, cancellationToken);
        return Ok(result);
    }

    [HttpPatch("orders/{id:int}/status")]
    public async Task<IActionResult> UpdateStatus(
        [FromRoute] int id,
        [FromBody] UpdateOrderStatusRequest request,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var updated = await baselineOrderQueryService.UpdateOrderStatusAsync(id, request.Status, cancellationToken);
        return updated ? NoContent() : NotFound();
    }
}
