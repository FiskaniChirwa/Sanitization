using Sanitization.Api.Handlers;
using Sanitization.Api.Middleware;

namespace Sanitization.Api.Extensions;

public static class MiddlewareExtensions
{
    public static IServiceCollection AddMiddleware(this IServiceCollection services)
    {
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddProblemDetails();

        services.AddHttpContextAccessor();
        services.AddTransient<CorrelationIdDelegatingHandler>();
        
        services.ConfigureHttpClientDefaults(http =>
        {
            http.AddHttpMessageHandler<CorrelationIdDelegatingHandler>();
        });
        return services;
    }

    public static IApplicationBuilder UseMiddlewares(this WebApplication app)
    {
        app.UseExceptionHandler();
        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseSerilogRequestLogging();

        return app;
    }
}