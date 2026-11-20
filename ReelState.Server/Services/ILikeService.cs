using System.Threading.Tasks;
using ReelState.Server.Models.DTOs;

namespace ReelState.Server.Services
{
    // What happened when a like was toggled. The controller turns this into an HTTP status code.
    public enum LikeOutcome
    {
        Success,          // 200
        PropertyNotFound, // 404
        Failed            // 400
    }

    public class ToggleLikeResult
    {
        public LikeOutcome Outcome { get; init; }
        public LikeResponseDto Response { get; init; } = new();
    }

    // The likes business logic, with no HTTP inside.
    public interface ILikeService
    {
        // Returns null when the property doesn't exist.
        Task<LikeStatusDto?> GetStatusAsync(string propertyId, string userId);

        Task<ToggleLikeResult> ToggleAsync(string propertyId, string userId);
    }
}