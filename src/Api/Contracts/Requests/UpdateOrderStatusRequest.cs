using System.ComponentModel.DataAnnotations;

namespace DotNetApiPerformanceLab.Api.Contracts.Requests;

public sealed class UpdateOrderStatusRequest
{
    [Required]
    [MaxLength(40)]
    public string Status { get; init; } = string.Empty;
}
