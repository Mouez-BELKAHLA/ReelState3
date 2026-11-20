using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using ReelState.Data;
using ReelState.Server.Models;
using ReelState.Server.Models.DTOs;

namespace ReelState.Server.Services
{
    // Moved from LikesController without changing behaviour.
    public class LikeService : ILikeService
    {
        private readonly ApplicationDbContext _context;
        private readonly NotificationService _notificationService;

        public LikeService(ApplicationDbContext context, NotificationService notificationService)
        {
            _context = context;
            _notificationService = notificationService;
        }

        public async Task<LikeStatusDto?> GetStatusAsync(string propertyId, string userId)
        {
            var property = await _context.Properties.FindAsync(propertyId);
            if (property == null)
            {
                return null;
            }

            var like = await _context.Likes
                .FirstOrDefaultAsync(l => l.PropertyId == propertyId && l.UserId == userId);

            var likesCount = await _context.Likes.CountAsync(l => l.PropertyId == propertyId);

            return new LikeStatusDto
            {
                IsSuccess = true,
                IsLiked = like != null,
                LikesCount = likesCount
            };
        }

        public async Task<ToggleLikeResult> ToggleAsync(string propertyId, string userId)
        {
            var property = await _context.Properties.FindAsync(propertyId);
            if (property == null)
            {
                return new ToggleLikeResult
                {
                    Outcome = LikeOutcome.PropertyNotFound,
                    Response = new LikeResponseDto { IsSuccess = false, Message = "Property not found" }
                };
            }

            var like = await _context.Likes
                .FirstOrDefaultAsync(l => l.PropertyId == propertyId && l.UserId == userId);

            // Check if we are liking our own property
            bool isOwnProperty = property.UserId == userId;

            if (like != null)
            {
                // Unlike: Remove existing like
                _context.Likes.Remove(like);
                await _context.SaveChangesAsync();

                var likesCount = await _context.Likes.CountAsync(l => l.PropertyId == propertyId);

                return new ToggleLikeResult
                {
                    Outcome = LikeOutcome.Success,
                    Response = new LikeResponseDto { IsSuccess = true, IsLiked = false, LikesCount = likesCount }
                };
            }

            try
            {
                // Like: Add new like
                like = new Like(propertyId, userId);
                _context.Likes.Add(like);
                await _context.SaveChangesAsync();

                // Only notify the owner if it's not the user's own property
                if (!isOwnProperty)
                {
                    try
                    {
                        await _notificationService.CreatePropertyLikeNotification(propertyId, userId);
                        Console.WriteLine($"Created property like notification for property {propertyId}");
                    }
                    catch (Exception ex)
                    {
                        // Log the error but don't fail the like operation
                        Console.WriteLine($"Error creating property like notification: {ex.Message}");
                    }
                }
                else
                {
                    Console.WriteLine($"Skip notification for user liking their own property {propertyId}");
                }

                var likesCount = await _context.Likes.CountAsync(l => l.PropertyId == propertyId);

                return new ToggleLikeResult
                {
                    Outcome = LikeOutcome.Success,
                    Response = new LikeResponseDto { IsSuccess = true, IsLiked = true, LikesCount = likesCount }
                };
            }
            catch (Exception ex)
            {
                return new ToggleLikeResult
                {
                    Outcome = LikeOutcome.Failed,
                    Response = new LikeResponseDto { IsSuccess = false, Message = $"Error adding like: {ex.Message}" }
                };
            }
        }
    }
}