using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Sanitization.Infrastructure.Data;

namespace Sanitization.IntegrationTests.Infrastructure;

public sealed class SanitizationApiFactory
    : WebApplicationFactory<Program>
{
    private readonly string _dbPath;

    public SanitizationApiFactory()
    {
        _dbPath = Path.Combine(
            Path.GetTempPath(),
            $"sanitization-tests-{Guid.NewGuid():N}.db");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) =>
        {
            var overrides = new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] =
                    $"Data Source={_dbPath}"
            };

            config.AddInMemoryCollection(overrides);
        });

        builder.ConfigureServices(_ =>
        {
            DatabaseInitializer.Initialize($"Data Source={_dbPath}");
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        try
        {
            if (File.Exists(_dbPath))
            {
                File.Delete(_dbPath);
            }
        }
        catch
        {
        }
    }
}
