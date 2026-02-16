using DotNetApiPerformanceLab.Api.Common.Caching;
using Microsoft.Extensions.Caching.Distributed;
using System.Text.Json;

namespace DotNetApiPerformanceLab.Api.Services.Optimized;

public sealed class OrderCacheService(IDistributedCache cache)
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken)
    {
        var payload = await cache.GetStringAsync(key, cancellationToken);
        if (string.IsNullOrWhiteSpace(payload))
        {
            return default;
        }

        return JsonSerializer.Deserialize<T>(payload, SerializerOptions);
    }

    public Task SetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.Serialize(value, SerializerOptions);
        return cache.SetStringAsync(
            key,
            payload,
            new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = ttl },
            cancellationToken);
    }

    public async Task<string> GetSearchVersionAsync(CancellationToken cancellationToken)
    {
        var version = await cache.GetStringAsync(CacheKeys.SearchVersionKey, cancellationToken);
        if (!string.IsNullOrWhiteSpace(version))
        {
            return version;
        }

        version = "1";
        await cache.SetStringAsync(
            CacheKeys.SearchVersionKey,
            version,
            new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(12) },
            cancellationToken);

        return version;
    }

    public Task InvalidateOrderAsync(int orderId, CancellationToken cancellationToken)
    {
        return cache.RemoveAsync(CacheKeys.OrderById(orderId), cancellationToken);
    }

    public Task BumpSearchVersionAsync(CancellationToken cancellationToken)
    {
        var newVersion = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString();
        return cache.SetStringAsync(
            CacheKeys.SearchVersionKey,
            newVersion,
            new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(12) },
            cancellationToken);
    }
}
