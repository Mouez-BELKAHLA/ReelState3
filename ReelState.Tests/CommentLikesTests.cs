using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ReelState.Data;
using ReelState.Server.Models;

// Tests of how CommentLikesController behaves TODAY.
// Run them before the refactor (they must pass), and again after (they must still pass).
public class CommentLikesTests : IClassFixture<TestApiFactory>
{
    private readonly TestApiFactory _factory;
    private readonly HttpClient _client;

    public CommentLikesTests(TestApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    // ---------- helpers ----------

    // Puts a comment straight into the in-memory database and returns its id.
    // Puts a property and a comment on it straight into the in-memory database, and returns the comment id.
    private async Task<string> SeedCommentAsync(string authorId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var property = new Property
        {
            Title = "Test property",
            Caption = "Test",
            PropertyType = "Apartment",
            VideoUrl = "https://example.com/video.mp4",
            UserId = authorId,
            Status = PropertyStatus.Approved
        };
        db.Properties.Add(property);

        var comment = new Comment
        {
            PropertyId = property.Id,
            UserId = authorId,
            Text = "Nice place"
        };
        db.Comments.Add(comment);

        await db.SaveChangesAsync();
        return comment.Id;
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

    // Counts the notifications created for one comment.
    private int CountNotifications(string commentId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return db.Notifications.Count(n => n.CommentId == commentId);
    }

    // ---------- GET status ----------

    [Fact]
    public async Task Status_without_token_returns_401()
    {
        var response = await _client.GetAsync("/api/v1/commentlikes/status/any-id");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Status_for_unknown_comment_returns_404()
    {
        var (client, _) = await LoggedInUserAsync();

        var response = await client.GetAsync("/api/v1/commentlikes/status/does-not-exist");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Status_for_new_comment_is_not_liked_with_zero_likes()
    {
        var (client, _) = await LoggedInUserAsync();
        var commentId = await SeedCommentAsync("some-author");

        var body = await client.GetFromJsonAsync<JsonElement>($"/api/v1/commentlikes/status/{commentId}");

        Assert.True(body.GetProperty("isSuccess").GetBoolean());
        Assert.False(body.GetProperty("isLiked").GetBoolean());
        Assert.Equal(0, body.GetProperty("likesCount").GetInt32());
    }

    // ---------- POST toggle ----------

    [Fact]
    public async Task Toggle_for_unknown_comment_returns_404()
    {
        var (client, _) = await LoggedInUserAsync();

        var response = await client.PostAsJsonAsync("/api/v1/commentlikes/toggle",
            new { commentId = "does-not-exist" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Toggle_twice_likes_then_unlikes()
    {
        var (client, _) = await LoggedInUserAsync();
        var commentId = await SeedCommentAsync("some-author");

        // First toggle: like
        var first = await client.PostAsJsonAsync("/api/v1/commentlikes/toggle", new { commentId });
        var firstBody = await first.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.True(firstBody.GetProperty("isLiked").GetBoolean());
        Assert.Equal(1, firstBody.GetProperty("likesCount").GetInt32());

        // Second toggle: unlike
        var second = await client.PostAsJsonAsync("/api/v1/commentlikes/toggle", new { commentId });
        var secondBody = await second.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.False(secondBody.GetProperty("isLiked").GetBoolean());
        Assert.Equal(0, secondBody.GetProperty("likesCount").GetInt32());
    }

    [Fact]
    public async Task Liking_someone_elses_comment_notifies_the_author()
    {
        var (_, authorId) = await LoggedInUserAsync();
        var (liker, _) = await LoggedInUserAsync();
        var commentId = await SeedCommentAsync(authorId);

        await liker.PostAsJsonAsync("/api/v1/commentlikes/toggle", new { commentId });

        Assert.Equal(1, CountNotifications(commentId));
    }

    [Fact]
    public async Task Liking_your_own_comment_creates_no_notification()
    {
        var (author, authorId) = await LoggedInUserAsync();
        var commentId = await SeedCommentAsync(authorId);

        await author.PostAsJsonAsync("/api/v1/commentlikes/toggle", new { commentId });

        Assert.Equal(0, CountNotifications(commentId));
    }
}