using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Sanitization.Api.Configurations;
using Sanitization.Api.Constants;
using Microsoft.AspNetCore.Mvc;

namespace Sanitization.Api.Extensions;

public static class RateLimitExtensions
{
    public static IServiceCollection AddRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var config = configuration
            .GetSection(ApiConstants.RateLimiting.ConfigurationSection)
            .Get<RateLimitingConfiguration>() ?? new RateLimitingConfiguration();

    Console.WriteLine($"[DEBUG] Rate Limiting Config: StrictPermitLimit={config.StrictPermitLimit}, EnablePerIpLimiting={config.EnablePerIpLimiting}");

        config.Validate();

        services.Configure<RateLimitingConfiguration>(
            configuration.GetSection(ApiConstants.RateLimiting.ConfigurationSection));

        services.AddRateLimiter(options =>
        {
            // Default Policy (General API usage)
            options.AddFixedWindowLimiter(ApiConstants.RateLimiting.DefaultPolicy, opt =>
            {
                opt.Window = TimeSpan.FromMinutes(config.WindowMinutes);
                opt.PermitLimit = config.PermitLimit;
                opt.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
                opt.QueueLimit = config.QueueLimit;
            });

            // Strict Policy (Mutations: POST, PUT, DELETE)
            options.AddFixedWindowLimiter(ApiConstants.RateLimiting.StrictPolicy, opt =>
            {
                opt.Window = TimeSpan.FromMinutes(config.StrictWindowMinutes);
                opt.PermitLimit = config.StrictPermitLimit;
                opt.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
                opt.QueueLimit = config.QueueLimit / 2; // Smaller queue for mutations
            });

            // Read-Only Policy (GET, HEAD)
            options.AddFixedWindowLimiter(ApiConstants.RateLimiting.ReadOnlyPolicy, opt =>
            {
                opt.Window = TimeSpan.FromMinutes(config.ReadOnlyWindowMinutes);
                opt.PermitLimit = config.ReadOnlyPermitLimit;
                opt.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
                opt.QueueLimit = config.QueueLimit;
            });

            // Per-IP Partitioning
            if (config.EnablePerIpLimiting)
            {
                options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                {
                    // Exclude health checks and metrics
                    var path = context.Request.Path.Value ?? string.Empty;
                    if (config.ExcludedPaths.Any(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
                    {
                        return RateLimitPartition.GetNoLimiter<string>("exempt");
                    }

                    // Get client IP (consider X-Forwarded-For if behind proxy)
                    var clientIp = context.Connection.RemoteIpAddress?.ToString() 
                        ?? context.Request.Headers["X-Forwarded-For"].FirstOrDefault() 
                        ?? "unknown";

                    // Select policy based on HTTP method
                    var policy = context.Request.Method switch
                    {
                        "GET" or "HEAD" => ApiConstants.RateLimiting.ReadOnlyPolicy,
                        "POST" or "PUT" or "DELETE" or "PATCH" => ApiConstants.RateLimiting.StrictPolicy,
                        _ => ApiConstants.RateLimiting.DefaultPolicy
                    };

                    return RateLimitPartition.GetFixedWindowLimiter(
                        partitionKey: $"{clientIp}:{policy}",
                        factory: _ => new FixedWindowRateLimiterOptions
                        {
                            Window = policy == ApiConstants.RateLimiting.StrictPolicy
                                ? TimeSpan.FromMinutes(config.StrictWindowMinutes)
                                : policy == ApiConstants.RateLimiting.ReadOnlyPolicy
                                    ? TimeSpan.FromMinutes(config.ReadOnlyWindowMinutes)
                                    : TimeSpan.FromMinutes(config.WindowMinutes),
                            PermitLimit = policy == ApiConstants.RateLimiting.StrictPolicy
                                ? config.StrictPermitLimit
                                : policy == ApiConstants.RateLimiting.ReadOnlyPolicy
                                    ? config.ReadOnlyPermitLimit
                                    : config.PermitLimit,
                            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                            QueueLimit = policy == ApiConstants.RateLimiting.StrictPolicy
                                ? config.QueueLimit / 2
                                : config.QueueLimit
                        });
                });
            }

            // Rejection Handler
            options.OnRejected = async (context, cancellationToken) =>
            {
                await HandleRateLimitRejection(context, config, cancellationToken);
            };
        });

        return services;
    }

    private static async Task HandleRateLimitRejection(
        OnRejectedContext context,
        RateLimitingConfiguration config,
        CancellationToken cancellationToken)
    {
        var httpContext = context.HttpContext;
        
        httpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        httpContext.Response.ContentType = ApiConstants.ContentTypes.ApplicationProblemJson;

        // Calculate permit limit from lease metadata or config
        var permitLimit = config.PermitLimit.ToString();

        // Standard rate limit headers
        httpContext.Response.Headers[ApiConstants.Headers.RateLimitLimit] = permitLimit;
        httpContext.Response.Headers[ApiConstants.Headers.RateLimitRemaining] = "0";

        // Calculate retry-after
        var retryAfterSeconds = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
            ? (int)retryAfter.TotalSeconds
            : (int)TimeSpan.FromMinutes(config.WindowMinutes).TotalSeconds;

        httpContext.Response.Headers[ApiConstants.Headers.RetryAfter] = retryAfterSeconds.ToString();

        // Reset timestamp (Unix epoch)
        var resetTime = DateTimeOffset.UtcNow.AddSeconds(retryAfterSeconds).ToUnixTimeSeconds();
        httpContext.Response.Headers[ApiConstants.Headers.RateLimitReset] = resetTime.ToString();

        // RFC 7807 Problem Details response
        var problemDetails = new ProblemDetails
        {
            Type = "https://httpstatuses.com/429",
            Title = "Too Many Requests",
            Detail = config.ErrorMessage,
            Status = StatusCodes.Status429TooManyRequests,
            Instance = httpContext.Request.Path,
            Extensions =
            {
                ["retryAfter"] = retryAfterSeconds,
                ["limit"] = permitLimit,
                ["resetAt"] = DateTimeOffset.FromUnixTimeSeconds(resetTime).ToString("o")
            }
        };

        // Add correlation ID if present
        if (httpContext.Items.TryGetValue(ApiConstants.Headers.CorrelationId, out var correlationId))
        {
            problemDetails.Extensions["correlationId"] = correlationId;
        }

        await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);
    }
}