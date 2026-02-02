using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Sanitization.Contracts.Requests;
using Sanitization.Contracts.Responses;
using Sanitization.IntegrationTests.Infrastructure;

namespace Sanitization.IntegrationTests.Controllers;

public class SensitiveWordsCacheInvalidationTests() : IntegrationTestBase()
{

    // ------------------------------------------------------------
    // GET LIST CACHE INVALIDATION
    // ------------------------------------------------------------

    [Fact]
    public async Task GetAll_ETagChanges_AfterCreate()
    {
        // First GET → initial ETag
        var first = await Client.GetAsync("/api/sensitive-words");
        first.StatusCode.Should().Be(HttpStatusCode.OK);
        var firstETag = first.Headers.ETag!.Tag;

        // CREATE → new word dynamically to avoid collisions
        var createReq = new CreateSensitiveWordRequest(
            $"cachetest-{Guid.NewGuid()}",
            "cache");
        var createResp = await Client.PostAsJsonAsync("/api/sensitive-words", createReq);
        createResp.EnsureSuccessStatusCode();

        // Second GET → must return new ETag
        var second = await Client.GetAsync("/api/sensitive-words");
        var secondETag = second.Headers.ETag!.Tag;

        firstETag.Should().NotBe(secondETag);
    }

    [Fact]
    public async Task GetAll_ETagChanges_AfterUpdate()
    {
        // CREATE a word first
        var word = $"update-{Guid.NewGuid()}";
        var createResp = await Client.PostAsJsonAsync(
            "/api/sensitive-words",
            new CreateSensitiveWordRequest(word, "update"));
        var created = await createResp.Content.ReadFromJsonAsync<SensitiveWordResponse>();

        // First GET → initial ETag
        var first = await Client.GetAsync("/api/sensitive-words");
        var firstETag = first.Headers.ETag!.Tag;

        // UPDATE → modify the word
        await Client.PutAsJsonAsync(
            $"/api/sensitive-words/{created!.Id}",
            new UpdateSensitiveWordRequest($"updated-{Guid.NewGuid()}", null, true));

        // Second GET → must return new ETag
        var second = await Client.GetAsync("/api/sensitive-words");
        var secondETag = second.Headers.ETag!.Tag;

        firstETag.Should().NotBe(secondETag);
    }

    [Fact]
    public async Task GetAll_ETagChanges_AfterDelete()
    {
        // CREATE a word first
        var word = $"delete-{Guid.NewGuid()}";
        var createResp = await Client.PostAsJsonAsync(
            "/api/sensitive-words",
            new CreateSensitiveWordRequest(word, "delete"));
        var created = await createResp.Content.ReadFromJsonAsync<SensitiveWordResponse>();

        // First GET → initial ETag
        var first = await Client.GetAsync("/api/sensitive-words");
        var firstETag = first.Headers.ETag!.Tag;

        // DELETE
        await Client.DeleteAsync($"/api/sensitive-words/{created!.Id}");

        // Second GET → must return new ETag
        var second = await Client.GetAsync("/api/sensitive-words");
        var secondETag = second.Headers.ETag!.Tag;

        firstETag.Should().NotBe(secondETag);
    }

    // ------------------------------------------------------------
    // GET BY ID CACHE INVALIDATION
    // ------------------------------------------------------------

    [Fact]
    public async Task GetById_ETagChanges_AfterUpdate()
    {
        // CREATE a word
        var word = $"item-{Guid.NewGuid()}";
        var createResp = await Client.PostAsJsonAsync(
            "/api/sensitive-words",
            new CreateSensitiveWordRequest(word, "item"));
        var created = await createResp.Content.ReadFromJsonAsync<SensitiveWordResponse>();

        // First GET → initial ETag
        var first = await Client.GetAsync($"/api/sensitive-words/{created!.Id}");
        var firstETag = first.Headers.ETag!.Tag;

        // UPDATE
        await Client.PutAsJsonAsync(
            $"/api/sensitive-words/{created.Id}",
            new UpdateSensitiveWordRequest($"updated-{Guid.NewGuid()}", null, true));

        // Second GET → must return new ETag
        var second = await Client.GetAsync($"/api/sensitive-words/{created.Id}");
        var secondETag = second.Headers.ETag!.Tag;

        firstETag.Should().NotBe(secondETag);
    }

    [Fact]
    public async Task GetById_Returns404_AfterDelete()
    {
        // CREATE a word
        var word = $"deleteitem-{Guid.NewGuid()}";
        var createResp = await Client.PostAsJsonAsync(
            "/api/sensitive-words",
            new CreateSensitiveWordRequest(word, "deleteitem"));
        var created = await createResp.Content.ReadFromJsonAsync<SensitiveWordResponse>();

        // DELETE
        await Client.DeleteAsync($"/api/sensitive-words/{created!.Id}");

        // GET → should 404
        var response = await Client.GetAsync($"/api/sensitive-words/{created.Id}");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
