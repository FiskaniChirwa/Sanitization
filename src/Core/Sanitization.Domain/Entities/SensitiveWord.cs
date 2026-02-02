namespace Sanitization.Domain.Entities;

/// <summary>
/// Domain entity representing a sensitive word in the system.
/// </summary>
public class SensitiveWord
{
    /// <summary>
    /// Unique identifier for the sensitive word.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// The sensitive word text (case-insensitive storage).
    /// </summary>
    public string Word { get; set; } = string.Empty;

    /// <summary>
    /// Optional category for grouping words (e.g., "profanity", "security").
    /// </summary>
    public string? Category { get; set; }

    /// <summary>
    /// Indicates whether the word is active (supports soft delete).
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Timestamp when the word was created.
    /// </summary>
    public DateTime CreatedDate { get; set; }
}