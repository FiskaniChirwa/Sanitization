using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Sanitization.Api.HealthChecks;

/// <summary>
/// Health check for in-memory cache functionality.
/// Tests ability to set and retrieve cached values.
/// </summary>
public class MemoryCacheHealthCheck : IHealthCheck
{
    private readonly IMemoryCache _cache;
    private readonly ILogger<MemoryCacheHealthCheck> _logger;

    public MemoryCacheHealthCheck(IMemoryCache cache, ILogger<MemoryCacheHealthCheck> logger)
    {
        _cache = cache;
        _logger = logger;
    }

    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            // Test cache write/read
            const string testKey = "_health_check_test";
            const string testValue = "healthy";

            _cache.Set(testKey, testValue, TimeSpan.FromSeconds(5));
            var retrieved = _cache.Get<string>(testKey);

            if (retrieved == testValue)
            {
                _cache.Remove(testKey);
                
                return Task.FromResult(HealthCheckResult.Healthy(
                    "Memory cache is functional",
                    data: new Dictionary<string, object>
                    {
                        ["cache_working"] = true
                    }));
            }

            return Task.FromResult(HealthCheckResult.Degraded(
                "Memory cache read/write test failed",
                data: new Dictionary<string, object>
                {
                    ["cache_working"] = false
                }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Memory cache health check failed");
            return Task.FromResult(HealthCheckResult.Degraded(
                "Memory cache encountered an error",
                exception: ex));
        }
    }
}