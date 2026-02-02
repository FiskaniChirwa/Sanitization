namespace Sanitization.Contracts.Responses;

/// <summary>
/// Response representing a sensitive word entity.
/// </summary>
/// <param name="Id">The unique identifier of the sensitive word</param>
/// <param name="Word">The sensitive word text</param>
/// <param name="Category">Optional category for grouping</param>
/// <param name="IsActive">Whether the word is currently active</param>
/// <param name="CreatedDate">When the word was added to the system</param>
public record SensitiveWordResponse(
    int Id,
    string Word,
    string? Category,
    bool IsActive,
    DateTime CreatedDate
);