namespace Sanitization.Contracts.Requests;

/// <summary>
/// Request parameters for retrieving sensitive words with filtering, sorting, and pagination.
/// </summary>
/// <param name="Search">Filter by word text (case-insensitive contains match)</param>
/// <param name="Category">Filter by category (exact match)</param>
/// <param name="IsActive">Include only active words (true), inactive (false), or all (null)</param>
/// <param name="SortBy">Field to sort by: Word, Category, or CreatedDate</param>
/// <param name="SortOrder">Sort direction: ASC or DESC</param>
/// <param name="Skip">Number of records to skip for pagination</param>
/// <param name="Take">Number of records to return (max 100)</param>
public record GetSensitiveWordsRequest(
    string? Search = null,
    string? Category = null,
    bool? IsActive = true,
    string? SortBy = "Word",
    string? SortOrder = "ASC",
    int Skip = 0,
    int Take = 10
);