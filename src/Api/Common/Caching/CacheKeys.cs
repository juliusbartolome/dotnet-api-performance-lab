using DotNetApiPerformanceLab.Api.Contracts.Requests;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace DotNetApiPerformanceLab.Api.Common.Caching;

public static class CacheKeys
{
    public const string SearchVersionKey = "cache:orders:search:version";

    public static string OrderById(int orderId) => $"cache:orders:byid:{orderId}";

    public static string OrderSearch(OrderSearchRequest request, string version)
    {
        var raw = string.Join('|',
            request.Status ?? string.Empty,
            request.Region ?? string.Empty,
            request.From?.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture) ?? string.Empty,
            request.To?.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture) ?? string.Empty,
            request.MinTotal?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
            request.MaxTotal?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
            request.Q ?? string.Empty,
            request.GetSafePage(),
            request.GetSafePageSize(),
            version);

        using var sha = SHA256.Create();
        var hash = Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();
        return $"cache:orders:search:{hash}";
    }
}
