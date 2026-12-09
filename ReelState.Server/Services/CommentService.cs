using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using ReelState.Data;
using ReelState.Server.Models;
using ReelState.Server.Models.DTOs;

namespace ReelState.Server.Services
{
    // Moved from CommentsController without changing behaviour.
    public class CommentService : ICommentService
    {
        private readonly ApplicationDbContext _context;
        private readonly NotificationService _notificationService;

        public CommentService(ApplicationDbContext context, NotificationService notificationService)
        {
            _context = context;
            _notificationService = notificationService;
        }

        public async Task<List<CommentResponseDto>> GetForPropertyAsync(string propertyId, string? currentUserId)
        {
            // Get only top-level comments (no parent)
            var comments = await _context.Comments
                .Include(c => c.User)
                .Include(c => c.Replies)
                    .ThenInclude(r => r.User)
                .Where(c => c.PropertyId == propertyId && c.ParentCommentId == null)
                .OrderByDescending(c => c.CreatedAt)
                .ToListAsync();

            // Map to DTOs with replies
            var commentDtos = new List<CommentResponseDto>();
            foreach (var comment in comments)
            {
                commentDtos.Add(await MapCommentWithRepliesAsync(comment, currentUserId));
            }

            return commentDtos;
        }

        public async Task<CommentResponseDto?> GetByIdAsync(string commentId, string? currentUserId)
        {
            var comment = await _context.Comments
                .Include(c => c.User)
                .Include(c => c.Replies)
                    .ThenInclude(r => r.User)
                .FirstOrDefaultAsync(c => c.Id == commentId);

            if (comment == null)
            {
                return null;
            }

            return await MapCommentWithRepliesAsync(comment, currentUserId);
        }

        public async Task<CreateCommentResult> CreateAsync(CommentCreateDto dto, string userId)
        {
            var property = await _context.Properties.FindAsync(dto.PropertyId);
            if (property == null)
            {
                return new CreateCommentResult { Outcome = CommentOutcome.PropertyNotFound };
            }

            // Create the comment
            var comment = new Comment
            {
                PropertyId = dto.PropertyId,
                UserId = userId,
                Text = dto.Text,
                CreatedAt = DateTime.UtcNow,
                ParentCommentId = dto.ParentCommentId
            };

            _context.Comments.Add(comment);
            await _context.SaveChangesAsync();

            // A failed notification must not fail the comment itself.
            try
            {
                await NotifyAsync(comment, userId);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error creating comment notification: {ex.Message}");
            }

            var user = await _context.Users.FindAsync(userId);
            return new CreateCommentResult
            {
                Outcome = CommentOutcome.Success,
                Comment = new CommentResponseDto
                {
                    Id = comment.Id,
                    UserId = comment.UserId,
                    Username = user != null ? $"{user.FirstName} {user.LastName}" : "Unknown User",
                    AvatarUrl = user?.ProfilePictureUrl ?? string.Empty,
                    Text = comment.Text,
                    CreatedAt = comment.CreatedAt,
                    ParentCommentId = comment.ParentCommentId,
                    Replies = new List<CommentResponseDto>()
                }
            };
        }

        public async Task<CommentOutcome> DeleteAsync(string commentId, string? userId)
        {
            var comment = await _context.Comments
                .Include(c => c.Replies)
                .FirstOrDefaultAsync(c => c.Id == commentId);

            if (comment == null)
            {
                return CommentOutcome.CommentNotFound;
            }

            if (comment.UserId != userId)
            {
                return CommentOutcome.NotOwner;
            }

            // Remove this comment and all its replies
            _context.Comments.Remove(comment);
            await _context.SaveChangesAsync();

            return CommentOutcome.Success;
        }

        // Who gets notified:
        // - a top-level comment notifies the property owner (NotificationService skips your own property);
        // - a reply notifies the author of the parent comment, unless you replied to yourself.
        private async Task NotifyAsync(Comment comment, string userId)
        {
            if (string.IsNullOrEmpty(comment.ParentCommentId))
            {
                await _notificationService.CreateNewCommentNotification(comment.PropertyId, comment.Id, userId);
                Console.WriteLine($"Created property comment notification for property {comment.PropertyId}");
                return;
            }

            var parentComment = await _context.Comments.FindAsync(comment.ParentCommentId);
            if (parentComment == null || parentComment.UserId == userId)
            {
                return;
            }

            var replier = await _context.Users.FindAsync(userId);
            var parentCommentOwner = await _context.Users.FindAsync(parentComment.UserId);
            if (replier == null || parentCommentOwner == null)
            {
                return;
            }

            var replierName = $"{replier.FirstName} {replier.LastName}".Trim();

            _context.Notifications.Add(new Notification
            {
                UserId = parentComment.UserId,
                SenderId = userId,
                Type = "comment",
                Message = $"{replierName} replied to your comment",
                PropertyId = comment.PropertyId,
                CommentId = comment.Id,
                IsRead = false,
                CreatedAt = DateTime.UtcNow
            });
            await _context.SaveChangesAsync();
            Console.WriteLine($"Created comment reply notification for user {parentComment.UserId}");
        }

        // Maps a comment and, recursively, its replies (oldest reply first).
        private async Task<CommentResponseDto> MapCommentWithRepliesAsync(Comment comment, string? currentUserId)
        {
            bool isLiked = false;
            if (!string.IsNullOrEmpty(currentUserId))
            {
                isLiked = await _context.CommentLikes
                    .AnyAsync(l => l.CommentId == comment.Id && l.UserId == currentUserId);
            }

            var likesCount = await _context.CommentLikes
                .CountAsync(l => l.CommentId == comment.Id);

            var dto = new CommentResponseDto
            {
                Id = comment.Id,
                UserId = comment.UserId,
                Username = comment.User != null ? $"{comment.User.FirstName} {comment.User.LastName}" : "Unknown User",
                AvatarUrl = comment.User != null && comment.User.ProfilePictureUrl != null ? comment.User.ProfilePictureUrl : string.Empty,
                Text = comment.Text,
                CreatedAt = comment.CreatedAt,
                ParentCommentId = comment.ParentCommentId,
                IsLiked = isLiked,
                LikesCount = likesCount,
                Replies = new List<CommentResponseDto>()
            };

            if (comment.Replies != null && comment.Replies.Any())
            {
                foreach (var reply in comment.Replies.OrderBy(r => r.CreatedAt))
                {
                    dto.Replies.Add(await MapCommentWithRepliesAsync(reply, currentUserId));
                }
            }

            return dto;
        }
    }
}
