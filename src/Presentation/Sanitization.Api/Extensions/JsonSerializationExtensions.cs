using System.Text.Json;
using System.Text.Json.Serialization;

namespace Sanitization.Api.Extensions;

public static class JsonSerializationExtensions
{
    public static IServiceCollection AddJsonSerialization(this IServiceCollection services)
    {
        services.AddControllers()
            .AddJsonOptions(options =>
            {
                var jsonOptions = options.JsonSerializerOptions;
                
                jsonOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
                jsonOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
                jsonOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
                
                jsonOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
                jsonOptions.MaxDepth = 64;
                
                jsonOptions.PropertyNameCaseInsensitive = true;
            });

        return services;
    }
}