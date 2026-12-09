using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using ReelState.Data;
using ReelState.Server.Models;
using ReelState.Server.Services;

// Tests of how CommentsController behaves TODAY.
// Run them before the refactor (they must pass), and again after (they must still pass).
public class CommentsTests : IClassFixture<TestApiFactory>
{
    private readonly TestApiFactory _factory;
    private readonly HttpClient _client;

    public CommentsTests(TestApiFactory factory)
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

    // Creates a user straight in the database and returns a client that sends their token, plus their id.
    // (Not through /auth/register: that endpoint allows only 10 calls a minute, and this class needs more users.)
    private async Task<(HttpClient Client, string UserId)> LoggedInUserAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var jwt = scope.ServiceProvider.GetRequiredService<IJwtService>();

        var email = $"{Guid.NewGuid():N}@example.com";
        var user = new ApplicationUser { UserName = email, Email = email, FirstName = "Test", LastName = "User" };
        var created = await users.CreateAsync(user, TestUsers.Password);
        Assert.True(created.Succeeded);

        var auth = await jwt.GenerateTokenAsync(user, new List<string> { "User" });

        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);

        return (client, user.Id);
    }

    // Posts a comment (or a reply when parentCommentId is set) and returns the new comment id.
    private static async Task<string> PostCommentAsync(HttpClient client, string propertyId, string text, string? parentCommentId = null)
    {
        var response = await client.PostAsJsonAsync("/api/v1/comments",
            new { propertyId, text, parentCommentId });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("id").GetString()!;
    }

    // Counts the notifications sent to one user about one comment.
    private int CountNotifications(string userId, string commentId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return db.Notifications.Count(n => n.UserId == userId && n.CommentId == commentId);
    }

    // ---------- GET comments of a property ----------

    [Fact]
    public async Task Property_with_no_comments_returns_empty_list_without_token()
    {
        var response = await _client.GetAsync("/api/v1/comments/property/no-comments-here");
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, body.GetArrayLength());
    }

    [Fact]
    public async Task Reply_is_listed_under_its_parent_not_at_top_level()
    {
        var (owner, ownerId) = await LoggedInUserAsync();
        var propertyId = await SeedPropertyAsync(ownerId);
        var parentId = await PostCommentAsync(owner, propertyId, "First!");
        await PostCommentAsync(owner, propertyId, "A reply", parentId);

        var body = await _client.GetFromJsonAsync<JsonElement>($"/api/v1/comments/property/{propertyId}");

        Assert.Equal(1, body.GetArrayLength());
        var parent = body[0];
        Assert.Equal("First!", parent.GetProperty("text").GetString());
        Assert.Equal(0, parent.GetProperty("likesCount").GetInt32());
        Assert.False(parent.GetProperty("isLiked").GetBoolean());
        Assert.Equal(1, parent.GetProperty("replies").GetArrayLength());
        Assert.Equal("A reply", parent.GetProperty("replies")[0].GetProperty("text").GetString());
    }

    // ---------- POST a comment ----------

    [Fact]
    public async Task Post_without_token_returns_401()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/comments",
            new { propertyId = "any", text = "Hello" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Post_on_unknown_property_returns_404()
    {
        var (client, _) = await LoggedInUserAsync();

        var response = await client.PostAsJsonAsync("/api/v1/comments",
            new { propertyId = "does-not-exist", text = "Hello" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Post_returns_201_with_the_new_comment()
    {
        var (client, userId) = await LoggedInUserAsync();
        var propertyId = await SeedPropertyAsync(userId);

        var response = await client.PostAsJsonAsync("/api/v1/comments",
            new { propertyId, text = "Nice view" });
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("Nice view", body.GetProperty("text").GetString());
        Assert.Equal(userId, body.GetProperty("userId").GetString());
        Assert.Equal("Test User", body.GetProperty("username").GetString());
    }

    // ---------- notifications ----------

    [Fact]
    public async Task Commenting_on_someone_elses_property_notifies_the_owner()
    {
        var (_, ownerId) = await LoggedInUserAsync();
        var (commenter, _) = await LoggedInUserAsync();
        var propertyId = await SeedPropertyAsync(ownerId);

        var commentId = await PostCommentAsync(commenter, propertyId, "Is it still available?");

        Assert.Equal(1, CountNotifications(ownerId, commentId));
    }

    [Fact]
    public async Task Commenting_on_your_own_property_creates_no_notification()
    {
        var (owner, ownerId) = await LoggedInUserAsync();
        var propertyId = await SeedPropertyAsync(ownerId);

        var commentId = await PostCommentAsync(owner, propertyId, "Open house on Sunday");

        Assert.Equal(0, CountNotifications(ownerId, commentId));
    }

    [Fact]
    public async Task Replying_to_someone_elses_comment_notifies_its_author()
    {
        var (author, authorId) = await LoggedInUserAsync();
        var (replier, _) = await LoggedInUserAsync();
        var propertyId = await SeedPropertyAsync(authorId);
        var parentId = await PostCommentAsync(author, propertyId, "Price?");

        var replyId = await PostCommentAsync(replier, propertyId, "Same question", parentId);

        Assert.Equal(1, CountNotifications(authorId, replyId));
    }

    // ---------- GET one comment ----------

    [Fact]
    public async Task Get_unknown_comment_returns_404()
    {
        var response = await _client.GetAsync("/api/v1/comments/does-not-exist");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---------- DELETE ----------

    [Fact]
    public async Task Delete_without_token_returns_401()
    {
        var response = await _client.DeleteAsync("/api/v1/comments/any-id");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Delete_unknown_comment_returns_404()
    {
        var (client, _) = await LoggedInUserAsync();

        var response = await client.DeleteAsync("/api/v1/comments/does-not-exist");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Deleting_someone_elses_comment_returns_403_and_keeps_it()
    {
        var (author, authorId) = await LoggedInUserAsync();
        var (other, _) = await LoggedInUserAsync();
        var propertyId = await SeedPropertyAsync(authorId);
        var commentId = await PostCommentAsync(author, propertyId, "Mine");

        var delete = await other.DeleteAsync($"/api/v1/comments/{commentId}");
        var get = await _client.GetAsync($"/api/v1/comments/{commentId}");

        Assert.Equal(HttpStatusCode.Forbidden, delete.StatusCode);
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
    }

    [Fact]
    public async Task Delete_own_comment_returns_204_and_removes_it()
    {
        var (client, userId) = await LoggedInUserAsync();
        var propertyId = await SeedPropertyAsync(userId);
        var commentId = await PostCommentAsync(client, propertyId, "Typo, deleting");

        var delete = await client.DeleteAsync($"/api/v1/comments/{commentId}");
        var get = await _client.GetAsync($"/api/v1/comments/{commentId}");

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
    }
}
