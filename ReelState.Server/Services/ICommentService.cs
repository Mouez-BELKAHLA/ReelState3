using System.Collections.Generic;
using System.Threading.Tasks;
using ReelState.Server.Models.DTOs;

namespace ReelState.Server.Services
{
    // What happened when a comment was created or deleted. The controller turns this into an HTTP status code.
    public enum CommentOutcome
    {
        Success,          // 201 on create, 204 on delete
        PropertyNotFound, // 404
        CommentNotFound,  // 404
        NotOwner          // 403
    }

    public class CreateCommentResult
    {
        public CommentOutcome Outcome { get; init; }

        // Only set when Outcome is Success.
        public CommentResponseDto? Comment { get; init; }
    }

    // The comments business logic, with no HTTP inside.
    public interface ICommentService
    {
        // Top-level comments of a property, newest first, each with its replies.
        // currentUserId is null for anonymous visitors (then IsLiked is always false).
        Task<List<CommentResponseDto>> GetForPropertyAsync(string propertyId, string? currentUserId);

        // Returns null when the comment doesn't exist.
        Task<CommentResponseDto?> GetByIdAsync(string commentId, string? currentUserId);

        Task<CreateCommentResult> CreateAsync(CommentCreateDto dto, string userId);

        Task<CommentOutcome> DeleteAsync(string commentId, string? userId);
    }
}
