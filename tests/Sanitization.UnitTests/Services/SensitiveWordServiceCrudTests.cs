using FluentAssertions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Moq;
using Sanitization.Application.Interfaces.Repositories;
using Sanitization.Application.Services;
using Sanitization.Contracts.Requests;
using Sanitization.Domain.Entities;

namespace Sanitization.UnitTests.Services;

public class SensitiveWordServiceCrudTests
{
    private readonly Mock<ISensitiveWordRepository> _repository;
    private readonly IMemoryCache _cache;
    private readonly Mock<ILogger<SensitiveWordService>> _logger;

    public SensitiveWordServiceCrudTests()
    {
        _repository = new Mock<ISensitiveWordRepository>();
        _cache = new MemoryCache(new MemoryCacheOptions());
        _logger = new Mock<ILogger<SensitiveWordService>>();
    }

    private SensitiveWordService CreateSut()
        => new(_repository.Object, _cache, _logger.Object);

    // ============================================================
    // GET ALL
    // ============================================================

    [Fact]
    public async Task GetAllAsync_NegativeSkip_ReturnsFailure()
    {
        var sut = CreateSut();

        var result = await sut.GetAllAsync(
            new GetSensitiveWordsRequest(
                Search: null,
                Category: null,
                IsActive: null,
                SortBy: "Word",
                SortOrder: "ASC",
                Skip: -1,
                Take: 10));

        result.IsSuccess.Should().BeFalse();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public async Task GetAllAsync_InvalidTake_ReturnsFailure(int take)
    {
        var sut = CreateSut();

        var result = await sut.GetAllAsync(
            new GetSensitiveWordsRequest(
                null, null, null, "Word", "ASC", 0, take));

        result.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task GetAllAsync_InvalidSortBy_ReturnsFailure()
    {
        var sut = CreateSut();

        var result = await sut.GetAllAsync(
            new GetSensitiveWordsRequest(
                null, null, null, "Invalid", "ASC", 0, 10));

        result.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task GetAllAsync_InvalidSortOrder_ReturnsFailure()
    {
        var sut = CreateSut();

        var result = await sut.GetAllAsync(
            new GetSensitiveWordsRequest(
                null, null, null, "Word", "INVALID", 0, 10));

        result.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task GetAllAsync_ValidRequest_ReturnsMappedResults()
    {
        _repository.Setup(r => r.GetAllAsync(
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<bool?>(),
                "Word",
                "ASC",
                0,
                10))
            .ReturnsAsync(new[]
            {
                new SensitiveWord
                {
                    Id = 1,
                    Word = "bad",
                    Category = "general",
                    IsActive = true,
                    CreatedDate = DateTime.UtcNow
                }
            });

        var sut = CreateSut();

        var result = await sut.GetAllAsync(
            new GetSensitiveWordsRequest(
                null, null, null, "Word", "ASC", 0, 10));

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().ContainSingle();
        result.Value.First().Word.Should().Be("bad");
    }

    [Fact]
    public async Task GetAllAsync_RepositoryThrows_ReturnsFailure()
    {
        _repository.Setup(r => r.GetAllAsync(
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<bool?>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<int>(),
                It.IsAny<int>()))
            .ThrowsAsync(new Exception("db error"));

        var sut = CreateSut();

        var result = await sut.GetAllAsync(
            new GetSensitiveWordsRequest(
                null, null, null, "Word", "ASC", 0, 10));

        result.IsSuccess.Should().BeFalse();
    }

    // ============================================================
    // GET BY ID
    // ============================================================

    [Fact]
    public async Task GetByIdAsync_NotFound_ReturnsFailure()
    {
        _repository.Setup(r => r.GetByIdAsync(1))
            .ReturnsAsync((SensitiveWord?)null);

        var sut = CreateSut();

        var result = await sut.GetByIdAsync(1);

        result.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task GetByIdAsync_Found_ReturnsMappedResult()
    {
        _repository.Setup(r => r.GetByIdAsync(1))
            .ReturnsAsync(new SensitiveWord
            {
                Id = 1,
                Word = "bad",
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            });

        var sut = CreateSut();

        var result = await sut.GetByIdAsync(1);

        result.IsSuccess.Should().BeTrue();
        result?.Value?.Word.Should().Be("bad");
    }

    [Fact]
    public async Task GetByIdAsync_Exception_ReturnsFailure()
    {
        _repository.Setup(r => r.GetByIdAsync(1))
            .ThrowsAsync(new Exception("boom"));

        var sut = CreateSut();

        var result = await sut.GetByIdAsync(1);

        result.IsSuccess.Should().BeFalse();
    }

    // ============================================================
    // CREATE
    // ============================================================

    [Fact]
    public async Task CreateAsync_InvalidWord_ReturnsFailure()
    {
        var sut = CreateSut();

        var result = await sut.CreateAsync(
            new CreateSensitiveWordRequest("!", null));

        result.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task CreateAsync_Duplicate_ReturnsFailure()
    {
        _repository.Setup(r => r.ExistsAsync("bad", null))
            .ReturnsAsync(true);

        var sut = CreateSut();

        var result = await sut.CreateAsync(
            new CreateSensitiveWordRequest("bad", null));

        result.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task CreateAsync_Success_InvalidatesCache()
    {
        _cache.Set("ActiveSensitiveWords", Array.Empty<SensitiveWord>());

        _repository.Setup(r => r.ExistsAsync("bad", null))
            .ReturnsAsync(false);

        _repository.Setup(r => r.CreateAsync(It.IsAny<SensitiveWord>()))
            .ReturnsAsync(new SensitiveWord
            {
                Id = 1,
                Word = "bad",
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            });

        var sut = CreateSut();

        var result = await sut.CreateAsync(
            new CreateSensitiveWordRequest("bad", "general"));

        result.IsSuccess.Should().BeTrue();
        _cache.TryGetValue("ActiveSensitiveWords", out _)
            .Should().BeFalse();
    }

    [Fact]
    public async Task CreateAsync_Exception_ReturnsFailure()
    {
        _repository.Setup(r => r.ExistsAsync(It.IsAny<string>(), null))
            .ThrowsAsync(new Exception("db down"));

        var sut = CreateSut();

        var result = await sut.CreateAsync(
            new CreateSensitiveWordRequest("bad", null));

        result.IsSuccess.Should().BeFalse();
    }

    // ============================================================
    // UPDATE
    // ============================================================

    [Fact]
    public async Task UpdateAsync_NotFound_ReturnsFailure()
    {
        _repository.Setup(r => r.GetByIdAsync(1))
            .ReturnsAsync((SensitiveWord?)null);

        var sut = CreateSut();

        var result = await sut.UpdateAsync(
            1,
            new UpdateSensitiveWordRequest("bad", null, true));

        result.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task UpdateAsync_Duplicate_ReturnsFailure()
    {
        _repository.Setup(r => r.GetByIdAsync(1))
            .ReturnsAsync(new SensitiveWord { Id = 1 });

        _repository.Setup(r => r.ExistsAsync("bad", 1))
            .ReturnsAsync(true);

        var sut = CreateSut();

        var result = await sut.UpdateAsync(
            1,
            new UpdateSensitiveWordRequest("bad", null, true));

        result.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task UpdateAsync_UpdateFails_ReturnsFailure()
    {
        _repository.Setup(r => r.GetByIdAsync(1))
            .ReturnsAsync(new SensitiveWord { Id = 1 });

        _repository.Setup(r => r.ExistsAsync("bad", 1))
            .ReturnsAsync(false);

        _repository.Setup(r => r.UpdateAsync(It.IsAny<SensitiveWord>()))
            .ReturnsAsync(false);

        var sut = CreateSut();

        var result = await sut.UpdateAsync(
            1,
            new UpdateSensitiveWordRequest("bad", null, true));

        result.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task UpdateAsync_Success_InvalidatesCache()
    {
        _cache.Set("ActiveSensitiveWords", Array.Empty<SensitiveWord>());

        _repository.Setup(r => r.GetByIdAsync(1))
            .ReturnsAsync(new SensitiveWord { Id = 1 });

        _repository.Setup(r => r.ExistsAsync("bad", 1))
            .ReturnsAsync(false);

        _repository.Setup(r => r.UpdateAsync(It.IsAny<SensitiveWord>()))
            .ReturnsAsync(true);

        var sut = CreateSut();

        var result = await sut.UpdateAsync(
            1,
            new UpdateSensitiveWordRequest("bad", "general", true ));

        result.IsSuccess.Should().BeTrue();
        _cache.TryGetValue("ActiveSensitiveWords", out _)
            .Should().BeFalse();
    }

    // ============================================================
    // DELETE
    // ============================================================

    [Fact]
    public async Task DeleteAsync_NotFound_ReturnsFailure()
    {
        _repository.Setup(r => r.DeleteAsync(1))
            .ReturnsAsync(false);

        var sut = CreateSut();

        var result = await sut.DeleteAsync(1);

        result.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task DeleteAsync_Success_InvalidatesCache()
    {
        _cache.Set("ActiveSensitiveWords", Array.Empty<SensitiveWord>());

        _repository.Setup(r => r.DeleteAsync(1))
            .ReturnsAsync(true);

        var sut = CreateSut();

        var result = await sut.DeleteAsync(1);

        result.IsSuccess.Should().BeTrue();
        _cache.TryGetValue("ActiveSensitiveWords", out _)
            .Should().BeFalse();
    }

    [Fact]
    public async Task DeleteAsync_Exception_ReturnsFailure()
    {
        _repository.Setup(r => r.DeleteAsync(1))
            .ThrowsAsync(new Exception("boom"));

        var sut = CreateSut();

        var result = await sut.DeleteAsync(1);

        result.IsSuccess.Should().BeFalse();
    }
}
