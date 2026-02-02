    using Sanitization.Api.Constants;

    namespace Sanitization.Api.Middleware;

    public class CorrelationIdMiddleware(RequestDelegate next)
    {
        private readonly RequestDelegate _next = next;

        public async Task InvokeAsync(HttpContext context)
        {
            var correlationId = context.Request.Headers[ApiConstants.Headers.CorrelationId].FirstOrDefault()
                ?? Guid.NewGuid().ToString();

            context.Items[ApiConstants.Headers.CorrelationId] = correlationId;

            context.Response.OnStarting(() =>
            {
                if (!context.Response.Headers.ContainsKey(ApiConstants.Headers.CorrelationId))
                {
                    context.Response.Headers.Append(ApiConstants.Headers.CorrelationId, correlationId);
                }
                return Task.CompletedTask;
            });

            await _next(context);
        }
    }