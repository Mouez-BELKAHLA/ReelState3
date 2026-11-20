using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ReelState.Data;
using ReelState.Server.Models;

// Tests of how LikesController behaves TODAY.
// Run them before the refactor (they must pass), and again after (they must still pass).
public class LikesTests : IClassFixture<TestApiFactory>
{
    private readonly TestApiFactory _factory;
    private readonly HttpClient _client;

    public LikesTests(TestApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    // ---------- helpers ----------

    // Puts a property straight into the in-memory database and returns its id.
    private async Task<string> SeedPropertyAsync(string ownerId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var property = new Property
        {
            Title = "Test property",
            Caption = "Test",
            PropertyType = "Apartment",
            VideoUrl = "https://example.com/video.mp4",
            UserId = ownerId,
            Status = PropertyStatus.Approved
        };

        db.Properties.Add(property);
        await db.SaveChangesAsync();
        return property.Id;
    }

    // Registers a new user and returns a client that sends their token, plus their id.
    private async Task<(HttpClient Client, string UserId)> LoggedInUserAsync()
    {
        var (_, body) = await TestUsers.RegisterAsync(_client);

        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", body.GetProperty("token").GetString());

        return (client, body.GetProperty("userId").GetString()!);
    }

    // Counts the notifications created for one property.
    private int CountNotifications(string propertyId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return db.Notifications.Count(n => n.PropertyId == propertyId);
    }

    // ---------- GET status ----------

    [Fact]
    public async Task Status_without_token_returns_401()
    {
        var response = await _client.GetAsync("/api/v1/likes/status/any-id");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Status_for_unknown_property_returns_404()
    {
        var (client, _) = await LoggedInUserAsync();

        var response = await client.GetAsync("/api/v1/likes/status/does-not-exist");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Status_for_new_property_is_not_liked_with_zero_likes()
    {
        var (client, _) = await LoggedInUserAsync();
        var propertyId = await SeedPropertyAsync("some-owner");

        var body = await client.GetFromJsonAsync<JsonElement>($"/api/v1/likes/status/{propertyId}");

        Assert.True(body.GetProperty("isSuccess").GetBoolean());
        Assert.False(body.GetProperty("isLiked").GetBoolean());
        Assert.Equal(0, body.GetProperty("likesCount").GetInt32());
    }

    // ---------- POST toggle ----------

    [Fact]
    public async Task Toggle_for_unknown_property_returns_404()
    {
        var (client, _) = await LoggedInUserAsync();

        var response = await client.PostAsJsonAsync("/api/v1/likes/toggle",
            new { propertyId = "does-not-exist" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Toggle_twice_likes_then_unlikes()
    {
        var (client, _) = await LoggedInUserAsync();
        var propertyId = await SeedPropertyAsync("some-owner");

        // First toggle: like
        var first = await client.PostAsJsonAsync("/api/v1/likes/toggle", new { propertyId });
        var firstBody = await first.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.True(firstBody.GetProperty("isLiked").GetBoolean());
        Assert.Equal(1, firstBody.GetProperty("likesCount").GetInt32());

        // Second toggle: unlike
        var second = await client.PostAsJsonAsync("/api/v1/likes/toggle", new { propertyId });
        var secondBody = await second.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.False(secondBody.GetProperty("isLiked").GetBoolean());
        Assert.Equal(0, secondBody.GetProperty("likesCount").GetInt32());
    }

    [Fact]
    public async Task Liking_someone_elses_property_notifies_the_owner()
    {
        var (owner, ownerId) = await LoggedInUserAsync();
        var (liker, _) = await LoggedInUserAsync();
        var propertyId = await SeedPropertyAsync(ownerId);

        await liker.PostAsJsonAsync("/api/v1/likes/toggle", new { propertyId });

        Assert.Equal(1, CountNotifications(propertyId));
    }

    [Fact]
    public async Task Liking_your_own_property_creates_no_notification()
    {
        var (owner, ownerId) = await LoggedInUserAsync();
        var propertyId = await SeedPropertyAsync(ownerId);

        await owner.PostAsJsonAsync("/api/v1/likes/toggle", new { propertyId });

        Assert.Equal(0, CountNotifications(propertyId));
    }
}