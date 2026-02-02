using FluentAssertions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Moq;
using Sanitization.Application.Interfaces.Repositories;
using Sanitization.Application.Services;
using Sanitization.Contracts.Requests;
using Sanitization.Domain.Entities;

namespace Sanitization.UnitTests.Services;

public class SensitiveWordServiceTests
{
    private readonly Mock<ISensitiveWordRepository> _repository;
    private readonly IMemoryCache _cache;
    private readonly Mock<ILogger<SensitiveWordService>> _logger;

    public SensitiveWordServiceTests()
    {
        _repository = new Mock<ISensitiveWordRepository>();
        _cache = new MemoryCache(new MemoryCacheOptions());
        _logger = new Mock<ILogger<SensitiveWordService>>();
    }

    private SensitiveWordService CreateSut()
        => new(_repository.Object, _cache, _logger.Object);

    // ------------------------------------------------------------
    // NULL / EMPTY INPUT
    // ------------------------------------------------------------

    [Fact]
    public async Task SanitizeAsync_TextIsNull_ReturnsEmptySuccessfulResponse()
    {
        var sut = CreateSut();

        var result = await sut.SanitizeAsync(
            new SanitizeRequest(null!, true));

        result.IsSuccess.Should().BeTrue();
        result?.Value?.SanitizedText.Should().BeEmpty();
        result?.Value?.WordsRedacted.Should().Be(0);
        result?.Value?.MatchedWords.Should().BeEmpty();
    }

    [Fact]
    public async Task SanitizeAsync_TextIsEmpty_ReturnsEmptySuccessfulResponse()
    {
        var sut = CreateSut();

        var result = await sut.SanitizeAsync(
            new SanitizeRequest(string.Empty, true));

        result.IsSuccess.Should().BeTrue();
        result?.Value?.SanitizedText.Should().BeEmpty();
        result?.Value?.WordsRedacted.Should().Be(0);
        result?.Value?.MatchedWords.Should().BeEmpty();
    }

    // ------------------------------------------------------------
    // LENGTH VALIDATION
    // ------------------------------------------------------------

    [Fact]
    public async Task SanitizeAsync_TextExceedsMaximumLength_ReturnsFailure()
    {
        var sut = CreateSut();
        var text = new string('a', 50_001);

        var result = await sut.SanitizeAsync(
            new SanitizeRequest(text, true));

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("maximum length");
    }

    // ------------------------------------------------------------
    // CACHE BEHAVIOR
    // ------------------------------------------------------------

    [Fact]
    public async Task SanitizeAsync_CacheHit_DoesNotCallRepository()
    {
        _cache.Set("ActiveSensitiveWords", new[]
        {
            new SensitiveWord { Word = "bad" }
        });

        var sut = CreateSut();

        var result = await sut.SanitizeAsync(
            new SanitizeRequest("bad", true));

        result.IsSuccess.Should().BeTrue();
        _repository.Verify(r => r.GetAllActiveWordsAsync(), Times.Never);
    }

    [Fact]
    public async Task SanitizeAsync_CacheMiss_FetchesFromRepositoryAndCaches()
    {
        _repository
            .Setup(r => r.GetAllActiveWordsAsync())
            .ReturnsAsync(new[]
            {
                new SensitiveWord { Word = "bad" }
            });

        var sut = CreateSut();

        await sut.SanitizeAsync(
            new SanitizeRequest("bad", true));

        _repository.Verify(r => r.GetAllActiveWordsAsync(), Times.Once);
        _cache.TryGetValue("ActiveSensitiveWords", out _)
            .Should().BeTrue();
    }

    // ------------------------------------------------------------
    // NO SENSITIVE WORDS
    // ------------------------------------------------------------

    [Fact]
    public async Task SanitizeAsync_NoSensitiveWords_ReturnsOriginalText()
    {
        _repository
            .Setup(r => r.GetAllActiveWordsAsync())
            .ReturnsAsync(Array.Empty<SensitiveWord>());

        var sut = CreateSut();

        var result = await sut.SanitizeAsync(
            new SanitizeRequest("clean text", true));

        result.IsSuccess.Should().BeTrue();
        result?.Value?.SanitizedText.Should().Be("clean text");
        result?.Value?.WordsRedacted.Should().Be(0);
        result?.Value?.MatchedWords.Should().BeEmpty();
    }

    // ------------------------------------------------------------
    // WORD MATCHING
    // ------------------------------------------------------------

    [Fact]
    public async Task SanitizeAsync_ReplacesWords_CaseInsensitive_WithBoundaries()
    {
        _repository
            .Setup(r => r.GetAllActiveWordsAsync())
            .ReturnsAsync(new[]
            {
                new SensitiveWord { Word = "bad" }
            });

        var sut = CreateSut();

        var result = await sut.SanitizeAsync(
            new SanitizeRequest("BAD bad Bad", true));

        result.IsSuccess.Should().BeTrue();
        result?.Value?.SanitizedText.Should().Be("*** *** ***");
        result?.Value?.WordsRedacted.Should().Be(3);
        result?.Value?.MatchedWords.Should().BeEquivalentTo("bad");
    }

    [Fact]
    public async Task SanitizeAsync_DoesNotReplacePartialWords()
    {
        _repository
            .Setup(r => r.GetAllActiveWordsAsync())
            .ReturnsAsync(new[]
            {
                new SensitiveWord { Word = "ass" }
            });

        var sut = CreateSut();

        var result = await sut.SanitizeAsync(
            new SanitizeRequest("class assignment", true));

        result.IsSuccess.Should().BeTrue();
        result?.Value?.SanitizedText.Should().Be("class assignment");
        result?.Value?.WordsRedacted.Should().Be(0);
        result?.Value?.MatchedWords.Should().BeEmpty();
    }

    // ------------------------------------------------------------
    // INCLUDE DETAILS FLAG
    // ------------------------------------------------------------

    [Fact]
    public async Task SanitizeAsync_IncludeDetailsFalse_HidesMetadata()
    {
        _repository
            .Setup(r => r.GetAllActiveWordsAsync())
            .ReturnsAsync(new[]
            {
                new SensitiveWord { Word = "bad" }
            });

        var sut = CreateSut();

        var result = await sut.SanitizeAsync(
            new SanitizeRequest("bad bad", false));

        result.IsSuccess.Should().BeTrue();
        result?.Value?.SanitizedText.Should().Be("*** ***");
        result?.Value?.WordsRedacted.Should().BeNull();
        result?.Value?.MatchedWords.Should().BeNull();
    }

    // ------------------------------------------------------------
    // MULTIPLE SENSITIVE WORDS
    // ------------------------------------------------------------

    [Fact]
    public async Task SanitizeAsync_MultipleSensitiveWords_AllReplaced()
    {
        _repository
            .Setup(r => r.GetAllActiveWordsAsync())
            .ReturnsAsync(new[]
            {
                new SensitiveWord { Word = "bad" },
                new SensitiveWord { Word = "ugly" }
            });

        var sut = CreateSut();

        var result = await sut.SanitizeAsync(
            new SanitizeRequest("bad and ugly", true));

        result?.Value?.SanitizedText.Should().Be("*** and ****");
        result?.Value?.WordsRedacted.Should().Be(2);
        result?.Value?.MatchedWords.Should()
            .BeEquivalentTo(new[] { "bad", "ugly" });
    }

    // ------------------------------------------------------------
    // EXCEPTION HANDLING
    // ------------------------------------------------------------

    [Fact]
    public async Task SanitizeAsync_RepositoryThrows_ReturnsFailure()
    {
        _repository
            .Setup(r => r.GetAllActiveWordsAsync())
            .ThrowsAsync(new Exception("db down"));

        var sut = CreateSut();

        var result = await sut.SanitizeAsync(
            new SanitizeRequest("bad", true));

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("error occurred");
    }
}
