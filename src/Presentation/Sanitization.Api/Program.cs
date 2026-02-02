
using Sanitization.Api.Extensions;

using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.ConfigureSerilog();

try
{
    Log.Information("Starting Sanitization.Api application");

    builder.Services.AddRateLimiting(builder.Configuration);
    builder.Services.AddApiVersioningConfiguration();
    builder.Services.AddJsonSerialization();
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerDocumentation();
    builder.Services.AddCaching();
    builder.Services.AddMiddleware();
    builder.Services.AddInfrastructure();
    builder.Services.AddHealthCheckConfiguration();
    var app = builder.Build();

    app.InitializeDatabase(builder.Configuration);
    app.UseSwaggerDocumentation();
    app.UseHttpsRedirection();
    app.UseResponseCompression();
    app.UseRateLimiter();
    app.UseOutputCache();
    app.UseAuthorization();
    app.MapControllers();
    app.UseHealthCheckEndpoints();

    app.Run();

}
catch (Exception ex)
{
    Log.Fatal(ex, "Application terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}

public partial class Program { }