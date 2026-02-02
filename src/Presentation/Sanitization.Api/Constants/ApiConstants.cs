namespace Sanitization.Api.Constants;

public static class ApiConstants
{
    public static class Headers
    {
        public const string CorrelationId = "X-Correlation-Id";
        public const string ApiVersion = "api-version";
        public const string XApiVersion = "x-api-version";

        // Rate Limiting Headers
        public const string RateLimitLimit = "X-RateLimit-Limit";
        public const string RateLimitRemaining = "X-RateLimit-Remaining";
        public const string RateLimitReset = "X-RateLimit-Reset";
        public const string RetryAfter = "Retry-After";
    }

        public static class ContentTypes
    {
        public const string ApplicationJson = "application/json";
        public const string ApplicationProblemJson = "application/problem+json";
    }

    public static class RateLimiting
    {
        public const string ConfigurationSection = "RateLimiting";
        // Policy Names
        public const string DefaultPolicy = "DefaultPolicy";
        public const string StrictPolicy = "StrictPolicy";
        public const string ReadOnlyPolicy = "ReadOnlyPolicy";

        // Error Messages
        public const string DefaultErrorMessage = "Rate limit exceeded. Please try again later.";
    }
}