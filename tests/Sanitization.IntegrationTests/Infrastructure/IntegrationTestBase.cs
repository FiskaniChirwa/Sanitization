using System.Net.Http.Headers;
using Xunit;

namespace Sanitization.IntegrationTests.Infrastructure;

public abstract class IntegrationTestBase
    : IClassFixture<SanitizationApiFactory>, IDisposable
{
    protected readonly HttpClient Client;
    private readonly SanitizationApiFactory _factory;

    protected IntegrationTestBase()
    {
        // Create a fresh factory (and DB) per test
        _factory = new SanitizationApiFactory();

        Client = _factory.CreateClient();
        Client.DefaultRequestHeaders.Add("api-version", "1.0");
        Client.DefaultRequestHeaders.Accept.Add(
            new MediaTypeWithQualityHeaderValue("application/json"));
    }

    /// <summary>
    /// Dispose of HttpClient and delete test DB.
    /// </summary>
    public void Dispose()
    {
        Client.Dispose();
        _factory.Dispose();
    }
}
