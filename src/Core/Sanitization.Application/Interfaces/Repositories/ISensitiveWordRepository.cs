using Sanitization.Domain.Entities;

namespace Sanitization.Application.Interfaces.Repositories;

/// <summary>
/// Repository interface for sensitive word data access operations.
/// </summary>
public interface ISensitiveWordRepository
{
    /// <summary>
    /// Retrieves all sensitive words with optional filtering, sorting, and pagination.
    /// </summary>
    /// <param name="search">Optional search term to filter by word text</param>
    /// <param name="category">Optional category filter</param>
    /// <param name="isActive">Filter by active status (null returns all)</param>
    /// <param name="sortBy">Field to sort by (Word, Category, CreatedDate)</param>
    /// <param name="sortOrder">Sort direction (ASC or DESC)</param>
    /// <param name="skip">Number of records to skip</param>
    /// <param name="take">Number of records to return</param>
    /// <returns>Collection of sensitive words matching criteria</returns>
    Task<IEnumerable<SensitiveWord>> GetAllAsync(
        string? search,
        string? category,
        bool? isActive,
        string sortBy,
        string sortOrder,
        int skip,
        int take);

    /// <summary>
    /// Retrieves a single sensitive word by its ID.
    /// </summary>
    /// <param name="id">The sensitive word ID</param>
    /// <returns>The sensitive word if found, null otherwise</returns>
    Task<SensitiveWord?> GetByIdAsync(int id);

    /// <summary>
    /// Retrieves a sensitive word by its text value (case-insensitive).
    /// </summary>
    /// <param name="word">The word to search for</param>
    /// <returns>The sensitive word if found, null otherwise</returns>
    Task<SensitiveWord?> GetByWordAsync(string word);

    /// <summary>
    /// Retrieves all active sensitive words for sanitization purposes.
    /// This method is optimized for the sanitization process and returns minimal data.
    /// </summary>
    /// <returns>Collection of active sensitive words</returns>
    Task<IEnumerable<SensitiveWord>> GetAllActiveWordsAsync();

    /// <summary>
    /// Creates a new sensitive word in the database.
    /// </summary>
    /// <param name="word">The sensitive word to create</param>
    /// <returns>The created sensitive word with generated ID</returns>
    Task<SensitiveWord> CreateAsync(SensitiveWord word);

    /// <summary>
    /// Updates an existing sensitive word.
    /// </summary>
    /// <param name="word">The sensitive word with updated values</param>
    /// <returns>True if update succeeded, false if word not found</returns>
    Task<bool> UpdateAsync(SensitiveWord word);

    /// <summary>
    /// Deletes a sensitive word from the database.
    /// </summary>
    /// <param name="id">The ID of the sensitive word to delete</param>
    /// <returns>True if deletion succeeded, false if word not found</returns>
    Task<bool> DeleteAsync(int id);

    /// <summary>
    /// Checks if a word already exists in the database (case-insensitive).
    /// </summary>
    /// <param name="word">The word to check</param>
    /// <param name="excludeId">Optional ID to exclude from check (for updates)</param>
    /// <returns>True if word exists, false otherwise</returns>
    Task<bool> ExistsAsync(string word, int? excludeId = null);
}