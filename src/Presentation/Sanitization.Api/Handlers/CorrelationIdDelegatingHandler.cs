using Sanitization.Api.Constants;

namespace Sanitization.Api.Handlers;

public class CorrelationIdDelegatingHandler(IHttpContextAccessor httpContextAccessor) : DelegatingHandler
{
    private readonly IHttpContextAccessor _httpContextAccessor = httpContextAccessor;

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var correlationId = _httpContextAccessor.HttpContext?.Items[ApiConstants.Headers.CorrelationId]?.ToString();

        if (!string.IsNullOrEmpty(correlationId))
        {
            request.Headers.TryAddWithoutValidation(ApiConstants.Headers.CorrelationId, correlationId);
        }

        return await base.SendAsync(request, cancellationToken);
    }
}