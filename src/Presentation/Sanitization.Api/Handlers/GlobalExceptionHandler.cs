using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Sanitization.Api.Constants;
using System.Data.Common;

namespace Sanitization.Api.Handlers;

/// <summary>
/// Global exception handler that catches unhandled exceptions and returns RFC 7807 Problem Details.
/// Maps common exceptions to appropriate HTTP status codes and sanitizes error messages for production.
/// </summary>
public class GlobalExceptionHandler(
    ILogger<GlobalExceptionHandler> logger,
    IHostEnvironment environment) : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger = logger;

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var correlationId = httpContext.Items[ApiConstants.Headers.CorrelationId]?.ToString()
            ?? httpContext.TraceIdentifier;

        _logger.LogError(
            exception,
            "Unhandled exception | Path: {Path} | Method: {Method} | CorrelationId: {CorrelationId}",
            httpContext.Request.Path,
            httpContext.Request.Method,
            correlationId
        );

        var (statusCode, title, detail) = MapException(exception);

        var problemDetails = new ProblemDetails
        {
            Type = $"https://httpstatuses.com/{statusCode}",
            Title = title,
            Status = statusCode,
            Detail = detail,
            Instance = httpContext.Request.Path,
            Extensions =
            {
                ["correlationId"] = correlationId,
                ["timestamp"] = DateTime.UtcNow.ToString("o")
            }
        };

        // Add stack trace in development only
        if (environment.IsDevelopment())
        {
            problemDetails.Extensions["stackTrace"] = exception.StackTrace;
            problemDetails.Extensions["exceptionType"] = exception.GetType().Name;

            if (exception.InnerException != null)
            {
                problemDetails.Extensions["innerException"] = exception.InnerException.Message;
            }
        }

        httpContext.Response.StatusCode = statusCode;
        httpContext.Response.ContentType = ApiConstants.ContentTypes.ApplicationProblemJson;

        await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);

        return true; // Exception handled
    }

    private (int StatusCode, string Title, string Detail) MapException(Exception exception)
    {
        return exception switch
        {
            // Authentication/Authorization
            UnauthorizedAccessException => (
                StatusCodes.Status401Unauthorized,
                "Unauthorized",
                "You are not authorized to access this resource."
            ),

            // Not Found
            KeyNotFoundException => (
                StatusCodes.Status404NotFound,
                "Resource Not Found",
                exception.Message
            ),

            // Bad Request - Validation
            ArgumentException or ArgumentNullException => (
                StatusCodes.Status400BadRequest,
                "Validation Error",
                exception.Message
            ),

            // Database Errors
            DbException dbEx => (
                StatusCodes.Status503ServiceUnavailable,
                "Database Error",
                environment.IsDevelopment()
                    ? $"Database operation failed: {dbEx.Message}"
                    : "A database error occurred. Please try again later."
            ),

            // Timeouts
            TimeoutException => (
                StatusCodes.Status504GatewayTimeout,
                "Operation Timeout",
                "The operation took too long to complete. Please try again."
            ),

            // Operation Cancelled (user cancelled request)
            OperationCanceledException => (
                StatusCodes.Status499ClientClosedRequest,
                "Request Cancelled",
                "The request was cancelled."
            ),

            // Invalid Operation
            InvalidOperationException => (
                StatusCodes.Status400BadRequest,
                "Invalid Operation",
                environment.IsDevelopment()
                    ? exception.Message
                    : "The requested operation is not valid."
            ),

            // Default: Internal Server Error
            _ => (
                StatusCodes.Status500InternalServerError,
                "Internal Server Error",
                environment.IsDevelopment()
                    ? exception.Message
                    : "An unexpected error occurred. Please try again later."
            )
        };
    }
}