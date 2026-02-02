namespace Sanitization.Api.Extensions;

public static class CachingExtensions
{
    public static IServiceCollection AddCaching(this IServiceCollection services)
    {
        services.AddOutputCache(options =>
        {
            options.AddBasePolicy(builder => builder.Cache());
        });

        services.AddMemoryCache();

        return services;
    }
}


