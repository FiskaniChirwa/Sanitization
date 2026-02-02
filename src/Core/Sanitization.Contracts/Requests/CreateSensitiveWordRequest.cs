namespace Sanitization.Contracts.Requests;

/// <summary>
/// Request to create a new sensitive word.
/// </summary>
/// <param name="Word">The sensitive word to add (2-100 characters, alphanumeric and basic punctuation)</param>
/// <param name="Category">Optional category for grouping (max 50 characters)</param>
public record CreateSensitiveWordRequest(
    string Word,
    string? Category = null
);