using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using ReelState.Data;
using ReelState.Server.Models;
using ReelState.Server.Models.DTOs;

namespace ReelState.Server.Services
{
    // Moved from CommentLikesController without changing behaviour.
    public class CommentLikeService : ICommentLikeService
    {
        private readonly ApplicationDbContext _context;
        private readonly NotificationService _notificationService;

        public CommentLikeService(ApplicationDbContext context, NotificationService notificationService)
        {
            _context = context;
            _notificationService = notificationService;
        }

        public async Task<CommentLikeStatusDto?> GetStatusAsync(string commentId, string userId)
        {
            var comment = await _context.Comments.FindAsync(commentId);
            if (comment == null)
            {
                return null;
            }

            var like = await _context.CommentLikes
                .FirstOrDefaultAsync(l => l.CommentId == commentId && l.UserId == userId);

            var likesCount = await _context.CommentLikes.CountAsync(l => l.CommentId == commentId);

            return new CommentLikeStatusDto
            {
                IsSuccess = true,
                IsLiked = like != null,
                LikesCount = likesCount
            };
        }

        public async Task<ToggleCommentLikeResult> ToggleAsync(string commentId, string userId)
        {
            var comment = await _context.Comments.FindAsync(commentId);
            if (comment == null)
            {
                return new ToggleCommentLikeResult
                {
                    Outcome = CommentLikeOutcome.CommentNotFound,
                    Response = new CommentLikeResponseDto { IsSuccess = false, Message = "Comment not found" }
                };
            }

            var like = await _context.CommentLikes
                .FirstOrDefaultAsync(l => l.CommentId == commentId && l.UserId == userId);

            if (like != null)
            {
                // Unlike: Remove existing like
                _context.CommentLikes.Remove(like);
                await _context.SaveChangesAsync();

                var likesCount = await _context.CommentLikes.CountAsync(l => l.CommentId == commentId);

                return new ToggleCommentLikeResult
                {
                    Outcome = CommentLikeOutcome.Success,
                    Response = new CommentLikeResponseDto { IsSuccess = true, IsLiked = false, LikesCount = likesCount }
                };
            }

            // Like: Add new like
            like = new CommentLike(commentId, userId);
            _context.CommentLikes.Add(like);
            await _context.SaveChangesAsync();

            // The notification service itself skips liking your own comment.
            try
            {
                await _notificationService.CreateCommentLikeNotification(commentId, userId);
                Console.WriteLine($"Created comment like notification for comment {commentId}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error creating comment like notification: {ex.Message}");
                // Continue even if notification fails
            }

            var newLikesCount = await _context.CommentLikes.CountAsync(l => l.CommentId == commentId);

            return new ToggleCommentLikeResult
            {
                Outcome = CommentLikeOutcome.Success,
                Response = new CommentLikeResponseDto { IsSuccess = true, IsLiked = true, LikesCount = newLikesCount }
            };
        }
    }
}