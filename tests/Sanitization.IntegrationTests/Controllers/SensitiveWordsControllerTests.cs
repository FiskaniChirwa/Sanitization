using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Sanitization.Contracts.Requests;
using Sanitization.Contracts.Responses;
using Sanitization.IntegrationTests.Infrastructure;
using Xunit;

namespace Sanitization.IntegrationTests.Controllers;

public class SensitiveWordsControllerTests : IntegrationTestBase
{
    public SensitiveWordsControllerTests()
        : base() { }

    // ------------------------------------------------------------
    // SANITIZE
    // ------------------------------------------------------------

    [Fact]
    public async Task Sanitize_ReturnsMaskedText_WithDetails()
    {
        var response = await Client.PostAsJsonAsync(
            "/api/sensitive-words/sanitize",
            new SanitizeRequest("SECRET secret Secret", true));

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<SanitizeResponse>();
        body!.SanitizedText.Should().Be("****** ****** ******");
        body.WordsRedacted.Should().Be(3);
        body.MatchedWords.Should().ContainSingle("secret");
    }

    [Fact]
    public async Task Sanitize_Returns200AndEmptyResult_WhenTextIsEmpty()
    {
        var response = await Client.PostAsJsonAsync(
            "/api/sensitive-words/sanitize",
            new SanitizeRequest("", true));

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<SanitizeResponse>();

        body.Should().NotBeNull();
        body!.SanitizedText.Should().BeEmpty();
        body.WordsRedacted.Should().Be(0);
        body.MatchedWords.Should().BeEmpty();
    }

    // ------------------------------------------------------------
    // GET ALL
    // ------------------------------------------------------------

    [Fact]
    public async Task GetAll_ReturnsWords_WithETag()
    {
        var response = await Client.GetAsync("/api/sensitive-words");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.ETag.Should().NotBeNull();

        var words = await response.Content
            .ReadFromJsonAsync<List<SensitiveWordResponse>>();

        words.Should().NotBeNull();
    }

    [Fact]
    public async Task GetAll_Returns304_WhenETagMatches()
    {
        var first = await Client.GetAsync("/api/sensitive-words");
        var etag = first.Headers.ETag!.Tag;

        var request = new HttpRequestMessage(
            HttpMethod.Get,
            "/api/sensitive-words");

        request.Headers.Add("If-None-Match", etag);

        var second = await Client.SendAsync(request);

        second.StatusCode.Should().Be(HttpStatusCode.NotModified);
    }

    [Fact]
    public async Task GetAll_Returns400_OnInvalidPagination()
    {
        var response = await Client.GetAsync(
            "/api/sensitive-words?take=-1");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    // ------------------------------------------------------------
    // GET BY ID
    // ------------------------------------------------------------

    [Fact]
    public async Task GetById_ReturnsWord_WhenExists()
    {
        var response = await Client.GetAsync("/api/sensitive-words/1");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.ETag.Should().NotBeNull();
    }

    [Fact]
    public async Task GetById_Returns404_WhenMissing()
    {
        var response = await Client.GetAsync("/api/sensitive-words/9999");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetById_Returns304_WhenETagMatches()
    {
        var first = await Client.GetAsync("/api/sensitive-words/1");
        var etag = first.Headers.ETag!.Tag;

        var request = new HttpRequestMessage(
            HttpMethod.Get,
            "/api/sensitive-words/1");

        request.Headers.Add("If-None-Match", etag);

        var second = await Client.SendAsync(request);

        second.StatusCode.Should().Be(HttpStatusCode.NotModified);
    }

    // ------------------------------------------------------------
    // CREATE
    // ------------------------------------------------------------

    [Fact]
    public async Task Create_Returns201_WithLocation()
    {
        var response = await Client.PostAsJsonAsync(
            "/api/sensitive-words",
            new CreateSensitiveWordRequest("integrationword", "test"));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Location.Should().NotBeNull();
    }

    [Fact]
    public async Task Create_Returns409_OnDuplicate()
    {
        var request = new CreateSensitiveWordRequest("duplicateword", null);

        await Client.PostAsJsonAsync("/api/sensitive-words", request);
        var response = await Client.PostAsJsonAsync("/api/sensitive-words", request);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Create_Returns400_OnInvalidWord()
    {
        var response = await Client.PostAsJsonAsync(
            "/api/sensitive-words",
            new CreateSensitiveWordRequest("x", null));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    // ------------------------------------------------------------
    // UPDATE
    // ------------------------------------------------------------

    [Fact]
    public async Task Update_Returns204_OnSuccess()
    {
        var response = await Client.PutAsJsonAsync(
            "/api/sensitive-words/1",
            new UpdateSensitiveWordRequest("updatedword", "test", true));

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Update_Returns404_WhenMissing()
    {
        var response = await Client.PutAsJsonAsync(
            "/api/sensitive-words/9999",
            new UpdateSensitiveWordRequest("word", null, true));

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Update_Returns409_OnDuplicate()
    {
        await Client.PostAsJsonAsync(
            "/api/sensitive-words",
            new CreateSensitiveWordRequest("conflictword", null));

        var response = await Client.PutAsJsonAsync(
            "/api/sensitive-words/1",
            new UpdateSensitiveWordRequest("conflictword", null, true));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    // ------------------------------------------------------------
    // DELETE
    // ------------------------------------------------------------

    [Fact]
    public async Task Delete_Returns204_OnSuccess()
    {
        var response = await Client.DeleteAsync("/api/sensitive-words/1");
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Delete_Returns404_WhenMissing()
    {
        var response = await Client.DeleteAsync("/api/sensitive-words/9999");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
