namespace Sanitization.Contracts.Requests;

/// <summary>
/// Request to update an existing sensitive word.
/// </summary>
/// <param name="Word">The updated word text (2-100 characters, alphanumeric and basic punctuation)</param>
/// <param name="Category">Optional category for grouping (max 50 characters)</param>
/// <param name="IsActive">Whether the word is active (soft delete support)</param>
public record UpdateSensitiveWordRequest(
    string Word,
    string? Category = null,
    bool IsActive = true
);