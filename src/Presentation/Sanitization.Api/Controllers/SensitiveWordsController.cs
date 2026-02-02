using Asp.Versioning;
using Sanitization.Application.Interfaces.Services;
using Sanitization.Contracts.Requests;
using Sanitization.Contracts.Responses;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Sanitization.Api.Constants;
using Microsoft.AspNetCore.RateLimiting;

namespace Sanitization.Api.Controllers;

/// <summary>
/// Controller for managing sensitive words and performing text sanitization.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/sensitive-words")]
[Produces("application/json")]
[EnableRateLimiting(ApiConstants.RateLimiting.DefaultPolicy)]
public class SensitiveWordsController(
    ISensitiveWordService service,
    ILogger<SensitiveWordsController> logger,
    IOutputCacheStore cacheStore) : ControllerBase
{
    /// <summary>
    /// Sanitizes input text by replacing sensitive words with asterisks.
    /// </summary>
    /// <param name="request">The text to sanitize and optional configuration</param>
    /// <returns>Sanitized text with sensitive words masked</returns>
    /// <remarks>
    /// Sample request:
    /// 
    ///     POST /api/sensitive-words/sanitize
    ///     {
    ///         "text": "You need to create a string",
    ///         "includeDetails": false
    ///     }
    ///     
    /// Sample response:
    /// 
    ///     {
    ///         "sanitizedText": "You need to ****** a string"
    ///     }
    ///     
    /// With details enabled:
    /// 
    ///     POST /api/sensitive-words/sanitize
    ///     {
    ///         "text": "You need to create a string",
    ///         "includeDetails": true
    ///     }
    ///     
    ///     {
    ///         "sanitizedText": "You need to ****** a string",
    ///         "wordsRedacted": 1,
    ///         "matchedWords": ["create"]
    ///     }
    ///     
    /// Features:
    /// - Case-insensitive matching
    /// - Whole word matching (won't mask "create" in "creation")
    /// - Length-preserving masking (each letter becomes an asterisk)
    /// - Max input: 50,000 characters
    /// </remarks>
    /// <response code="200">Text successfully sanitized</response>
    /// <response code="400">Invalid input (empty, null, or exceeds 50,000 characters)</response>
    [HttpPost("sanitize")]
    [ProducesResponseType(typeof(SanitizeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [EnableRateLimiting(ApiConstants.RateLimiting.ReadOnlyPolicy)]
    public async Task<ActionResult<SanitizeResponse>> Sanitize([FromBody] SanitizeRequest request)
    {
        var result = await service.SanitizeAsync(request);

        if (!result.IsSuccess)
        {
            logger.LogWarning("Sanitization failed: {Error}", result.Error);
            return BadRequest(new ProblemDetails
            {
                Type = "https://httpstatuses.com/400",
                Title = "Validation Error",
                Detail = result.Error,
                Status = StatusCodes.Status400BadRequest,
                Instance = HttpContext.Request.Path
            });
        }

        return Ok(result.Value);
    }

    /// <summary>
    /// Retrieves sensitive words based on search, filter, sort, and pagination criteria.
    /// </summary>
    /// <param name="request">Search, filtering, and pagination parameters</param>
    /// <returns>A paginated collection of sensitive words matching the criteria</returns>
    /// <remarks>
    /// Sample request:
    /// 
    ///     GET /api/sensitive-words?search=bad&amp;category=profanity&amp;sortBy=Word&amp;sortOrder=ASC&amp;skip=0&amp;take=10
    ///     Headers:
    ///       api-version: 1.0
    ///       If-None-Match: "abc123..." (optional, for ETag caching)
    ///     
    /// Pagination:
    /// - Skip: Number of items to skip (default: 0)
    /// - Take: Number of items to return (default: 10, max: 100)
    /// 
    /// Filtering:
    /// - Search: Case-insensitive text search in word field
    /// - Category: Exact category match
    /// - IsActive: true (active only), false (inactive only), null (all)
    /// 
    /// Sorting:
    /// - SortBy: Word, Category, CreatedDate
    /// - SortOrder: ASC, DESC
    /// 
    /// Features:
    /// - Output caching for 5 minutes (server-side, reduces DB queries)
    /// - ETags for efficient bandwidth usage (returns 304 Not Modified if data unchanged)
    /// - Cache automatically invalidated when words are added/updated/deleted
    /// </remarks>
    /// <response code="200">Returns the filtered list of sensitive words with ETag header</response>
    /// <response code="304">Not Modified - client's cached version is still valid</response>
    /// <response code="400">Invalid request parameters (invalid SortBy field or negative skip/take)</response>
    // [HttpHead]
    [HttpGet]
    [OutputCache(
        Duration = 300,
        VaryByQueryKeys = new[] { "search", "category", "isActive", "sortBy", "sortOrder", "skip", "take" },
        Tags = new[] { "sensitive-words-list" })]
    [ProducesResponseType(typeof(IEnumerable<SensitiveWordResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [EnableRateLimiting(ApiConstants.RateLimiting.StrictPolicy)]
    public async Task<ActionResult<IEnumerable<SensitiveWordResponse>>> GetAll([FromQuery] GetSensitiveWordsRequest request)
    {
        var result = await service.GetAllAsync(request);

        if (!result.IsSuccess)
        {
            logger.LogWarning("GetAll request failed: {Error}", result.Error);
            return BadRequest(new ProblemDetails
            {
                Type = "https://httpstatuses.com/400",
                Title = "Validation Error",
                Detail = result.Error,
                Status = StatusCodes.Status400BadRequest,
                Instance = HttpContext.Request.Path
            });
        }

        var etag = GenerateETag(result.Value);

        if (Request.Headers.TryGetValue("If-None-Match", out var clientETag) && clientETag == etag)
        {
            logger.LogDebug("ETag match - returning 304 Not Modified");
            return StatusCode(StatusCodes.Status304NotModified);
        }

        Response.Headers.Append("ETag", etag);
        Response.Headers.Append("Cache-Control", "private, max-age=300");

        return Ok(result.Value);
    }

    /// <summary>
    /// Retrieves a single sensitive word by its unique identifier.
    /// </summary>
    /// <param name="id">The sensitive word's unique identifier</param>
    /// <returns>Sensitive word details</returns>
    /// <remarks>
    /// Sample request:
    /// 
    ///     GET /api/sensitive-words/1
    ///     Headers:
    ///       api-version: 1.0
    ///       If-None-Match: "xyz789..." (optional, for ETag caching)
    ///       
    /// Features:
    /// - Output caching for 5 minutes per word ID
    /// - ETags for bandwidth optimization
    /// - Cache automatically invalidated when this word is updated/deleted
    /// </remarks>
    /// <response code="200">Returns the sensitive word with ETag header</response>
    /// <response code="304">Not Modified - client's cached version is still valid</response>
    /// <response code="404">Sensitive word not found</response>
    // [HttpHead]
    [HttpGet("{id:int}")]
    [OutputCache(
        Duration = 300,
        VaryByRouteValueNames = new[] { "id" },
        Tags = new[] { "sensitive-words-list" })] // Same tag for list invalidation
    [ProducesResponseType(typeof(SensitiveWordResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [EnableRateLimiting(ApiConstants.RateLimiting.StrictPolicy)]
    public async Task<ActionResult<SensitiveWordResponse>> GetById(int id)
    {
        var result = await service.GetByIdAsync(id);

        if (!result.IsSuccess)
        {
            logger.LogDebug("Sensitive word {Id} not found", id);
            return NotFound(new ProblemDetails
            {
                Type = "https://httpstatuses.com/404",
                Title = "Resource Not Found",
                Detail = result.Error,
                Status = StatusCodes.Status404NotFound,
                Instance = $"/api/sensitive-words/{id}"
            });
        }

        var etag = GenerateETag(result.Value);

        if (Request.Headers.TryGetValue("If-None-Match", out var clientETag) && clientETag == etag)
        {
            logger.LogDebug("ETag match for sensitive word {Id} - returning 304 Not Modified", id);
            return StatusCode(StatusCodes.Status304NotModified);
        }

        Response.Headers.Append("ETag", etag);
        Response.Headers.Append("Cache-Control", "private, max-age=300");

        return Ok(result.Value);
    }

    /// <summary>
    /// Creates a new sensitive word.
    /// </summary>
    /// <param name="request">The sensitive word details</param>
    /// <returns>The created sensitive word</returns>
    /// <remarks>
    /// Sample request:
    /// 
    ///     POST /api/sensitive-words
    ///     {
    ///         "word": "badword",
    ///         "category": "profanity"
    ///     }
    ///     
    /// Validation Rules:
    /// - Word: 2-100 characters, alphanumeric and basic punctuation (.-')
    /// - Word: Trimmed and checked for duplicates (case-insensitive)
    /// - Category: Optional, max 50 characters
    /// 
    /// Note: Cache for GET endpoints is automatically invalidated after creation.
    /// </remarks>
    /// <response code="201">Sensitive word created successfully with Location header</response>
    /// <response code="400">Validation error (invalid format, too short/long)</response>
    /// <response code="409">A sensitive word with this value already exists</response>
    [HttpPost]
    [ProducesResponseType(typeof(SensitiveWordResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [EnableRateLimiting(ApiConstants.RateLimiting.StrictPolicy)]
    public async Task<IActionResult> Create([FromBody] CreateSensitiveWordRequest request)
    {
        var result = await service.CreateAsync(request);

        if (!result.IsSuccess)
        {
            logger.LogWarning("Sensitive word creation failed: {Error}", result.Error);

            // Check if it's a duplicate (conflict)
            if (result.Error.Contains("already exists", StringComparison.OrdinalIgnoreCase))
            {
                return Conflict(new ProblemDetails
                {
                    Type = "https://httpstatuses.com/409",
                    Title = "Conflict",
                    Detail = result.Error,
                    Status = StatusCodes.Status409Conflict,
                    Instance = HttpContext.Request.Path
                });
            }

            return BadRequest(new ProblemDetails
            {
                Type = "https://httpstatuses.com/400",
                Title = "Validation Error",
                Detail = result.Error,
                Status = StatusCodes.Status400BadRequest,
                Instance = HttpContext.Request.Path
            });
        }

        // Invalidate cache after successful creation
        await InvalidateCacheAsync();

        return CreatedAtAction(nameof(GetById), new { id = result.Value!.Id }, result.Value);
    }

    /// <summary>
    /// Updates an existing sensitive word's information.
    /// </summary>
    /// <param name="id">The sensitive word ID from the route</param>
    /// <param name="request">The updated sensitive word details</param>
    /// <returns>No content on success</returns>
    /// <remarks>
    /// Sample request:
    /// 
    ///     PUT /api/sensitive-words/1
    ///     {
    ///         "word": "updatedword",
    ///         "category": "profanity",
    ///         "isActive": true
    ///     }
    ///     
    /// Validation Rules:
    /// - Word: 2-100 characters, alphanumeric and basic punctuation (.-')
    /// - Word: Trimmed and checked for duplicates (case-insensitive, excluding current word)
    /// - Category: Optional, max 50 characters
    /// - IsActive: Used for soft delete functionality
    /// 
    /// Note: Cache for GET endpoints is automatically invalidated after update.
    /// </remarks>
    /// <response code="204">Update successful</response>
    /// <response code="400">Validation error (invalid format, too short/long)</response>
    /// <response code="404">Sensitive word not found</response>
    /// <response code="409">Another sensitive word with this value already exists</response>
    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [EnableRateLimiting(ApiConstants.RateLimiting.StrictPolicy)]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateSensitiveWordRequest request)
    {
        var result = await service.UpdateAsync(id, request);

        if (!result.IsSuccess)
        {
            if (result.Error.Contains("not found", StringComparison.OrdinalIgnoreCase))
            {
                return NotFound(new ProblemDetails
                {
                    Type = "https://httpstatuses.com/404",
                    Title = "Resource Not Found",
                    Detail = result.Error,
                    Status = StatusCodes.Status404NotFound,
                    Instance = $"/api/sensitive-words/{id}"
                });
            }

            if (result.Error.Contains("already exists", StringComparison.OrdinalIgnoreCase))
            {
                return Conflict(new ProblemDetails
                {
                    Type = "https://httpstatuses.com/409",
                    Title = "Conflict",
                    Detail = result.Error,
                    Status = StatusCodes.Status409Conflict,
                    Instance = HttpContext.Request.Path
                });
            }

            return BadRequest(new ProblemDetails
            {
                Type = "https://httpstatuses.com/400",
                Title = "Validation Error",
                Detail = result.Error,
                Status = StatusCodes.Status400BadRequest,
                Instance = HttpContext.Request.Path
            });
        }

        // Invalidate cache after successful update
        await InvalidateCacheAsync();
        InvalidateItemCache(id);

        return NoContent();
    }

    /// <summary>
    /// Deletes a sensitive word by ID.
    /// </summary>
    /// <param name="id">The sensitive word ID to delete</param>
    /// <returns>No content on success</returns>
    /// <remarks>
    /// Sample request:
    /// 
    ///     DELETE /api/sensitive-words/1
    ///     
    /// This performs a hard delete. For soft delete functionality, use PUT with IsActive = false.
    /// 
    /// Note: Cache for GET endpoints is automatically invalidated after deletion.
    /// </remarks>
    /// <response code="204">Delete successful</response>
    /// <response code="404">Sensitive word not found</response>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [EnableRateLimiting(ApiConstants.RateLimiting.StrictPolicy)]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await service.DeleteAsync(id);

        if (!result.IsSuccess)
        {
            logger.LogWarning("Delete failed for sensitive word {Id}: {Error}", id, result.Error);
            return NotFound(new ProblemDetails
            {
                Type = "https://httpstatuses.com/404",
                Title = "Resource Not Found",
                Detail = result.Error,
                Status = StatusCodes.Status404NotFound,
                Instance = $"/api/sensitive-words/{id}"
            });
        }

        // Invalidate cache after successful deletion
        await InvalidateCacheAsync();
        InvalidateItemCache(id);

        return NoContent();
    }

    /// <summary>
    /// Generates an ETag hash from the response data for caching purposes.
    /// </summary>
    /// <param name="data">The response object to hash</param>
    /// <returns>A quoted Base64-encoded SHA256 hash suitable for ETag header</returns>
    private static string GenerateETag(object? data)
    {
        if (data == null) return "\"null\"";

        var json = JsonSerializer.Serialize(data);
        var bytes = Encoding.UTF8.GetBytes(json);
        var hash = SHA256.HashData(bytes);

        return $"\"{Convert.ToBase64String(hash)}\"";
    }

    /// <summary>
    /// Invalidates the output cache for the sensitive words list.
    /// Called afterCreate, Update, or Delete operations to ensure fresh data.
    /// </summary>
    private async Task InvalidateCacheAsync()
    {
        try
        {
            await cacheStore.EvictByTagAsync("sensitive-words-list", CancellationToken.None);
            logger.LogInformation("Invalidated sensitive words list cache");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to invalidate cache");
        }
    }

    /// <summary>
    /// Invalidates the output cache for a specific sensitive word item.
    /// Called after Update or Delete operations on individual items.
    /// </summary>
    private void InvalidateItemCache(int id)
    {
        try
        {
            // Since we use the same tag for both list and items, this is already handled by InvalidateCacheAsync()
            // But keeping this method for explicit intent and future flexibility
            logger.LogDebug("Item cache for sensitive word {Id} invalidated via list cache", id);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to invalidate item cache for {Id}", id);
        }
    }
}