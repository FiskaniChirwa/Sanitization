using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Sanitization.Api.HealthChecks;

namespace Sanitization.Api.Extensions;

public static class HealthCheckExtensions
{
    public static IServiceCollection AddHealthCheckConfiguration(this IServiceCollection services)
    {
        services.AddHealthChecks()
            // Database health check
            .AddCheck<DatabaseHealthCheck>(
                "database",
                failureStatus: HealthStatus.Unhealthy,
                tags: new[] { "db", "sql", "ready" })
            
            // Memory cache health check
            .AddCheck<MemoryCacheHealthCheck>(
                "memory-cache",
                failureStatus: HealthStatus.Degraded,
                tags: new[] { "cache", "memory" })
            
            // Self health check (always healthy if API is running)
            .AddCheck("self", () => HealthCheckResult.Healthy("API is running"), 
                tags: new[] { "live" });

        return services;
    }

    public static IApplicationBuilder UseHealthCheckEndpoints(this WebApplication app)
    {
        // Liveness probe - just checks if app is running
        app.MapHealthChecks("/health/live", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains("live")
        });

        // Readiness probe - checks if app is ready to serve traffic
        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains("ready") || check.Tags.Contains("db")
        });

        // Detailed health check - all checks with details
        app.MapHealthChecks("/health", new HealthCheckOptions
        {
            ResponseWriter = HealthCheckResponseWriter.WriteDetailedResponse
        });

        return app;
    }
}