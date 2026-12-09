using System.Threading.Tasks;
using ReelState.Server.Models.DTOs;

namespace ReelState.Server.Services
{
    // What happened when a comment like was toggled. The controller turns this into an HTTP status code.
    public enum CommentLikeOutcome
    {
        Success,         // 200
        CommentNotFound  // 404
    }

    public class ToggleCommentLikeResult
    {
        public CommentLikeOutcome Outcome { get; init; }
        public CommentLikeResponseDto Response { get; init; } = new();
    }

    // The comment-likes business logic, with no HTTP inside.
    public interface ICommentLikeService
    {
        // Returns null when the comment doesn't exist.
        Task<CommentLikeStatusDto?> GetStatusAsync(string commentId, string userId);

        Task<ToggleCommentLikeResult> ToggleAsync(string commentId, string userId);
    }
}