
using Sanitization.Api.Constants;

namespace Sanitization.Api.Configurations;

public class RateLimitingConfiguration
{
    // Default Policy Settings
    public int PermitLimit { get; set; } = 100;
    public int WindowMinutes { get; set; } = 1;
    public int QueueLimit { get; set; } = 10;
    public string ErrorMessage { get; set; } = ApiConstants.RateLimiting.DefaultErrorMessage;
    
    // Strict Policy (for mutations: POST/PUT/DELETE)
    public int StrictPermitLimit { get; set; } = 20;
    public int StrictWindowMinutes { get; set; } = 1;
    
    // Read-Only Policy (for GET requests)
    public int ReadOnlyPermitLimit { get; set; } = 200;
    public int ReadOnlyWindowMinutes { get; set; } = 1;
    
    // Per-IP Limiting
    public bool EnablePerIpLimiting { get; set; } = true;
    
    // Paths to exclude from rate limiting (health checks, metrics)
    public string[] ExcludedPaths { get; set; } = 
    {
        "/health",
        "/health/ready",
        "/health/live",
        "/metrics"
    };
    
    public void Validate()
    {
        if (PermitLimit <= 0)
            throw new InvalidOperationException("PermitLimit must be greater than 0");
        
        if (WindowMinutes <= 0)
            throw new InvalidOperationException("WindowMinutes must be greater than 0");
        
        if (QueueLimit < 0)
            throw new InvalidOperationException("QueueLimit cannot be negative");
        
        if (StrictPermitLimit <= 0)
            throw new InvalidOperationException("StrictPermitLimit must be greater than 0");
        
        if (ReadOnlyPermitLimit <= 0)
            throw new InvalidOperationException("ReadOnlyPermitLimit must be greater than 0");
        
        if (string.IsNullOrWhiteSpace(ErrorMessage))
            throw new InvalidOperationException("ErrorMessage cannot be empty");
    }
}