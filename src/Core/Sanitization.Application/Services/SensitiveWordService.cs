using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Sanitization.Application.Interfaces.Repositories;
using Sanitization.Application.Interfaces.Services;
using Sanitization.Contracts.Common;
using Sanitization.Contracts.Requests;
using Sanitization.Contracts.Responses;
using Sanitization.Domain.Entities;
using System.Text.RegularExpressions;

namespace Sanitization.Application.Services;

/// <summary>
/// Service implementation for managing sensitive words and performing text sanitization.
/// </summary>
public class SensitiveWordService : ISensitiveWordService
{
    private readonly ISensitiveWordRepository _repository;
    private readonly IMemoryCache _cache;
    private readonly ILogger<SensitiveWordService> _logger;
    private const string CacheKey = "ActiveSensitiveWords";
    private static readonly TimeSpan CacheExpiration = TimeSpan.FromHours(1);

    // Validation constants
    private const int MinWordLength = 2;
    private const int MaxWordLength = 100;
    private const int MaxCategoryLength = 50;
    private const int MaxSanitizationTextLength = 50000;
    private static readonly Regex WordValidationRegex = new(@"^[a-zA-Z0-9.\-']+$", RegexOptions.Compiled);

    public SensitiveWordService(
        ISensitiveWordRepository repository,
        IMemoryCache cache,
        ILogger<SensitiveWordService> logger)
    {
        _repository = repository;
        _cache = cache;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task<Result<SanitizeResponse>> SanitizeAsync(SanitizeRequest request)
    {
        // Validate input
        if (string.IsNullOrEmpty(request.Text))
        {
            return Result<SanitizeResponse>.Success(new SanitizeResponse
            {
                SanitizedText = string.Empty,
                WordsRedacted = request.IncludeDetails ? 0 : null,
                MatchedWords = request.IncludeDetails ? Array.Empty<string>() : null
            });
        }

        if (request.Text.Length > MaxSanitizationTextLength)
        {
            return Result<SanitizeResponse>.Failure(
                $"Text exceeds maximum length of {MaxSanitizationTextLength} characters");
        }

        try
        {
            // Get active sensitive words (cached)
            var sensitiveWords = await GetCachedSensitiveWordsAsync();

            if (!sensitiveWords.Any())
            {
                _logger.LogDebug("No sensitive words found, returning original text");
                return Result<SanitizeResponse>.Success(new SanitizeResponse
                {
                    SanitizedText = request.Text,
                    WordsRedacted = request.IncludeDetails ? 0 : null,
                    MatchedWords = request.IncludeDetails ? Array.Empty<string>() : null
                });
            }

            // Perform sanitization
            var (sanitizedText, matchedWords) = SanitizeText(request.Text, sensitiveWords);

            var response = new SanitizeResponse
            {
                SanitizedText = sanitizedText,
                WordsRedacted = request.IncludeDetails ? matchedWords.Count : null,
                MatchedWords = request.IncludeDetails ? matchedWords.Distinct(StringComparer.OrdinalIgnoreCase) : null
            };

            _logger.LogInformation("Sanitized text with {Count} sensitive words redacted", matchedWords.Count);

            return Result<SanitizeResponse>.Success(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during text sanitization");
            return Result<SanitizeResponse>.Failure("An error occurred during sanitization");
        }
    }

    /// <inheritdoc/>
    public async Task<Result<IEnumerable<SensitiveWordResponse>>> GetAllAsync(GetSensitiveWordsRequest request)
    {
        // Validate pagination
        if (request.Skip < 0)
        {
            return Result<IEnumerable<SensitiveWordResponse>>.Failure("Skip value cannot be negative");
        }

        if (request.Take <= 0 || request.Take > 100)
        {
            return Result<IEnumerable<SensitiveWordResponse>>.Failure("Take value must be between 1 and 100");
        }

        // Validate sort parameters
        var allowedSortFields = new[] { "Word", "Category", "CreatedDate" };
        if (!allowedSortFields.Contains(request.SortBy, StringComparer.OrdinalIgnoreCase))
        {
            return Result<IEnumerable<SensitiveWordResponse>>.Failure(
                $"Invalid SortBy value. Allowed values: {string.Join(", ", allowedSortFields)}");
        }

        var allowedSortOrders = new[] { "ASC", "DESC" };
        if (!allowedSortOrders.Contains(request.SortOrder, StringComparer.OrdinalIgnoreCase))
        {
            return Result<IEnumerable<SensitiveWordResponse>>.Failure(
                "Invalid SortOrder value. Allowed values: ASC, DESC");
        }

        try
        {
            var words = await _repository.GetAllAsync(
                request.Search,
                request.Category,
                request.IsActive,
                request.SortBy!,
                request.SortOrder!,
                request.Skip,
                request.Take);

            var responses = words.Select(MapToResponse);

            return Result<IEnumerable<SensitiveWordResponse>>.Success(responses);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving sensitive words");
            return Result<IEnumerable<SensitiveWordResponse>>.Failure("An error occurred while retrieving sensitive words");
        }
    }

    /// <inheritdoc/>
    public async Task<Result<SensitiveWordResponse>> GetByIdAsync(int id)
    {
        try
        {
            var word = await _repository.GetByIdAsync(id);

            if (word == null)
            {
                return Result<SensitiveWordResponse>.Failure("Sensitive word not found");
            }

            return Result<SensitiveWordResponse>.Success(MapToResponse(word));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving sensitive word {Id}", id);
            return Result<SensitiveWordResponse>.Failure("An error occurred while retrieving the sensitive word");
        }
    }

    /// <inheritdoc/>
    public async Task<Result<SensitiveWordResponse>> CreateAsync(CreateSensitiveWordRequest request)
    {
        // Validate and sanitize input
        var validationResult = ValidateWord(request.Word, request.Category);
        if (!validationResult.IsSuccess)
        {
            return Result<SensitiveWordResponse>.Failure(validationResult.Error);
        }

        var trimmedWord = request.Word.Trim();

        try
        {
            // Check for duplicates
            if (await _repository.ExistsAsync(trimmedWord))
            {
                return Result<SensitiveWordResponse>.Failure(
                    $"A sensitive word '{trimmedWord}' already exists");
            }

            var entity = new SensitiveWord
            {
                Word = trimmedWord,
                Category = request.Category?.Trim(),
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            };

            var created = await _repository.CreateAsync(entity);

            // Invalidate cache
            _cache.Remove(CacheKey);
            _logger.LogInformation("Created sensitive word {Word} with ID {Id}", created.Word, created.Id);

            return Result<SensitiveWordResponse>.Success(MapToResponse(created));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating sensitive word");
            return Result<SensitiveWordResponse>.Failure("An error occurred while creating the sensitive word");
        }
    }

    /// <inheritdoc/>
    public async Task<Result> UpdateAsync(int id, UpdateSensitiveWordRequest request)
    {
        // Validate and sanitize input
        var validationResult = ValidateWord(request.Word, request.Category);
        if (!validationResult.IsSuccess)
        {
            return Result.Failure(validationResult.Error);
        }

        var trimmedWord = request.Word.Trim();

        try
        {
            // Check if word exists
            var existing = await _repository.GetByIdAsync(id);
            if (existing == null)
            {
                return Result.Failure("Sensitive word not found");
            }

            // Check for duplicates (excluding current word)
            if (await _repository.ExistsAsync(trimmedWord, id))
            {
                return Result.Failure(
                    $"Another sensitive word '{trimmedWord}' already exists");
            }

            existing.Word = trimmedWord;
            existing.Category = request.Category?.Trim();
            existing.IsActive = request.IsActive;

            var updated = await _repository.UpdateAsync(existing);

            if (!updated)
            {
                return Result.Failure("Failed to update sensitive word");
            }

            // Invalidate cache
            _cache.Remove(CacheKey);
            _logger.LogInformation("Updated sensitive word {Id}", id);

            return Result.Success();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating sensitive word {Id}", id);
            return Result.Failure("An error occurred while updating the sensitive word");
        }
    }

    /// <inheritdoc/>
    public async Task<Result> DeleteAsync(int id)
    {
        try
        {
            var deleted = await _repository.DeleteAsync(id);

            if (!deleted)
            {
                return Result.Failure("Sensitive word not found");
            }

            // Invalidate cache
            _cache.Remove(CacheKey);
            _logger.LogInformation("Deleted sensitive word {Id}", id);

            return Result.Success();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting sensitive word {Id}", id);
            return Result.Failure("An error occurred while deleting the sensitive word");
        }
    }

    /// <summary>
    /// Retrieves cached active sensitive words or fetches from repository if cache is empty.
    /// </summary>
    private async Task<IEnumerable<SensitiveWord>> GetCachedSensitiveWordsAsync()
    {
        if (_cache.TryGetValue(CacheKey, out IEnumerable<SensitiveWord>? cachedWords) && cachedWords != null)
        {
            _logger.LogDebug("Retrieved {Count} sensitive words from cache", cachedWords.Count());
            return cachedWords;
        }

        _logger.LogDebug("Cache miss - fetching sensitive words from database");
        var words = await _repository.GetAllActiveWordsAsync();

        _cache.Set(CacheKey, words, CacheExpiration);
        _logger.LogInformation("Cached {Count} active sensitive words for {Duration} minutes",
            words.Count(), CacheExpiration.TotalMinutes);

        return words;
    }

    /// <summary>
    /// Sanitizes text by replacing sensitive words with asterisks.
    /// Uses word boundary matching to avoid partial word replacements.
    /// </summary>
    private (string sanitizedText, List<string> matchedWords) SanitizeText(
        string text,
        IEnumerable<SensitiveWord> sensitiveWords)
    {
        var result = text;
        var matchedWords = new List<string>();

        foreach (var sensitiveWord in sensitiveWords)
        {
            // Create regex pattern for whole word matching (case-insensitive)
            var pattern = $@"\b{Regex.Escape(sensitiveWord.Word)}\b";
            var regex = new Regex(pattern, RegexOptions.IgnoreCase);

            var matches = regex.Matches(result);
            if (matches.Count > 0)
            {
                // Replace each occurrence with asterisks matching the length
                result = regex.Replace(result, match =>
                {
                    matchedWords.Add(sensitiveWord.Word);
                    return new string('*', match.Length);
                });
            }
        }

        return (result, matchedWords);
    }

    /// <summary>
    /// Validates a sensitive word for length and allowed characters.
    /// </summary>
    private Result ValidateWord(string word, string? category)
    {
        if (string.IsNullOrWhiteSpace(word))
        {
            return Result.Failure("Word cannot be empty");
        }

        var trimmedWord = word.Trim();

        if (trimmedWord.Length < MinWordLength)
        {
            return Result.Failure($"Word must be at least {MinWordLength} characters long");
        }

        if (trimmedWord.Length > MaxWordLength)
        {
            return Result.Failure($"Word cannot exceed {MaxWordLength} characters");
        }

        if (!WordValidationRegex.IsMatch(trimmedWord))
        {
            return Result.Failure("Word can only contain alphanumeric characters and basic punctuation (. - ')");
        }

        if (!string.IsNullOrWhiteSpace(category) && category.Length > MaxCategoryLength)
        {
            return Result.Failure($"Category cannot exceed {MaxCategoryLength} characters");
        }

        return Result.Success();
    }

    /// <summary>
    /// Maps a domain entity to a response DTO.
    /// </summary>
    private static SensitiveWordResponse MapToResponse(SensitiveWord word)
    {
        return new SensitiveWordResponse(
            word.Id,
            word.Word,
            word.Category,
            word.IsActive,
            word.CreatedDate);
    }
}