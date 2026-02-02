namespace Sanitization.Contracts.Responses;

/// <summary>
/// Response containing sanitized text with optional details about the sanitization.
/// </summary>
public record SanitizeResponse
{
    /// <summary>
    /// The text with sensitive words masked using asterisks.
    /// </summary>
    public required string SanitizedText { get; init; }

    /// <summary>
    /// Number of sensitive words that were redacted (only included when IncludeDetails = true).
    /// </summary>
    public int? WordsRedacted { get; init; }

    /// <summary>
    /// List of sensitive words that were found and masked (only included when IncludeDetails = true).
    /// </summary>
    public IEnumerable<string>? MatchedWords { get; init; }
}