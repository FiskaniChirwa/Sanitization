using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Sanitization.Api.Extensions;

public static class SwaggerExtensions
{
    public static IServiceCollection AddSwaggerDocumentation(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();

        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Sanitization Product API",
                Version = "v1",
                Description = "RESTful API for managing sensitive words and sanitizing text. " +
                      "Built with .NET 8, Dapper, and SQLite for cross-platform compatibility.",
                Contact = new OpenApiContact
                {
                    Name = "Fiskani Chirwa",
                },
                License = new OpenApiLicense
                {
                    Name = "MIT License",
                    Url = new Uri("https://opensource.org/licenses/MIT")
                }
            });

            // Include XML comments for rich documentation
            IncludeXmlComments(options, "Sanitization.Api.xml");
            IncludeXmlComments(options, "Sanitization.Contracts.xml");
            IncludeXmlComments(options, "Sanitization.Domain.xml");

            options.EnableAnnotations();
            options.CustomSchemaIds(type => type.FullName?.Replace("+", "."));
        });

        return services;
    }

    public static IApplicationBuilder UseSwaggerDocumentation(this WebApplication app)
    {
        app.UseSwagger();
        app.UseSwaggerUI(options =>
        {
            options.SwaggerEndpoint("/swagger/v1/swagger.json", "Sanitization Product API v1");
            options.RoutePrefix = string.Empty;
            options.DisplayRequestDuration();
            options.DocExpansion(Swashbuckle.AspNetCore.SwaggerUI.DocExpansion.None);
            options.DefaultModelsExpandDepth(-1);
            options.EnableDeepLinking();
            options.EnableFilter();
            options.EnableTryItOutByDefault();
        });

        return app;
    }

    private static void IncludeXmlComments(SwaggerGenOptions options, string fileName)
    {
        var xmlPath = Path.Combine(AppContext.BaseDirectory, fileName);
        if (File.Exists(xmlPath))
        {
            options.IncludeXmlComments(xmlPath, includeControllerXmlComments: true);
        }
    }
}