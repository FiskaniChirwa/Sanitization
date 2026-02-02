

using Sanitization.Contracts.Common;
using Sanitization.Contracts.Requests;
using Sanitization.Contracts.Responses;

namespace Sanitization.Application.Interfaces.Services;

/// <summary>
/// Service for managing sensitive words and performing text sanitization.
/// </summary>
public interface ISensitiveWordService
{
    /// <summary>
    /// Sanitizes input text by replacing sensitive words with asterisks.
    /// </summary>
    /// <param name="request">The sanitization request containing text and options</param>
    /// <returns>Result containing sanitized text and optional metadata</returns>
    Task<Result<SanitizeResponse>> SanitizeAsync(SanitizeRequest request);

    /// <summary>
    /// Retrieves all sensitive words with filtering, sorting, and pagination.
    /// </summary>
    /// <param name="request">The query parameters for filtering and pagination</param>
    /// <returns>Result containing a collection of sensitive words</returns>
    Task<Result<IEnumerable<SensitiveWordResponse>>> GetAllAsync(GetSensitiveWordsRequest request);

    /// <summary>
    /// Retrieves a single sensitive word by its unique identifier.
    /// </summary>
    /// <param name="id">The sensitive word ID</param>
    /// <returns>Result containing the sensitive word if found</returns>
    Task<Result<SensitiveWordResponse>> GetByIdAsync(int id);

    /// <summary>
    /// Creates a new sensitive word.
    /// </summary>
    /// <param name="request">The sensitive word details</param>
    /// <returns>Result containing the created sensitive word</returns>
    Task<Result<SensitiveWordResponse>> CreateAsync(CreateSensitiveWordRequest request);

    /// <summary>
    /// Updates an existing sensitive word.
    /// </summary>
    /// <param name="id">The ID of the sensitive word to update</param>
    /// <param name="request">The updated sensitive word details</param>
    /// <returns>Result indicating success or failure</returns>
    Task<Result> UpdateAsync(int id, UpdateSensitiveWordRequest request);

    /// <summary>
    /// Deletes a sensitive word by ID.
    /// </summary>
    /// <param name="id">The ID of the sensitive word to delete</param>
    /// <returns>Result indicating success or failure</returns>
    Task<Result> DeleteAsync(int id);
}