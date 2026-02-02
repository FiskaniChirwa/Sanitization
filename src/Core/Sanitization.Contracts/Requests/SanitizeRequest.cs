namespace Sanitization.Contracts.Requests;

/// <summary>
/// Request to sanitize text by masking sensitive words.
/// </summary>
/// <param name="Text">The text to sanitize (max 50,000 characters)</param>
/// <param name="IncludeDetails">Whether to include metadata about sanitization in the response</param>
public record SanitizeRequest(
    string Text,
    bool IncludeDetails = false
);