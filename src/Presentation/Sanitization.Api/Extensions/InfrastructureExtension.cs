
using Sanitization.Application.Interfaces.Repositories;
using Sanitization.Application.Interfaces.Services;
using Sanitization.Application.Services;
using Sanitization.Infrastructure.Data;
using Sanitization.Infrastructure.Repositories;

namespace Sanitization.Api.Extensions;

public static class InfrastructureExtensions
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        // Response Compression
        services.AddResponseCompression(options =>
        {
            options.EnableForHttps = true;
        });

        // Dependency Injection
        services.AddScoped<ISensitiveWordRepository, SensitiveWordRepository>();
        services.AddScoped<ISensitiveWordService, SensitiveWordService>();

        return services;
    }

        public static void InitializeDatabase(
        this WebApplication app,
        IConfiguration configuration)
    {
        try
        {
            var connectionString =
                configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException(
                    "Connection string 'DefaultConnection' not found");

            Console.WriteLine("======================================");
            Console.WriteLine("Database Initialization");
            Console.WriteLine("======================================");

            DatabaseInitializer.Initialize(connectionString);

            var recordCount =
                DatabaseInitializer.VerifyInitialization(connectionString);

            Console.WriteLine($"✓ Database ready with {recordCount} sensitive words");
            Console.WriteLine("======================================\n");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ Database initialization failed: {ex.Message}");
            Console.WriteLine(
                "Application will continue, but database operations may fail.\n");
        }
    }
}
