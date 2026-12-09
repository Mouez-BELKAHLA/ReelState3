using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReelState.Server.Models.DTOs;
using ReelState.Server.Services;

namespace ReelState.Server.Controllers
{
    [Asp.Versioning.ApiVersion("1.0")]
    [Route("api/[controller]")]
    [Route("api/v{version:apiVersion}/[controller]")]
    [ApiController]
    public class CommentLikesController : ControllerBase
    {
        private readonly ICommentLikeService _commentLikeService;

        public CommentLikesController(ICommentLikeService commentLikeService)
        {
            _commentLikeService = commentLikeService;
        }

        // GET: api/CommentLikes/status/{commentId}
        [HttpGet("status/{commentId}")]
        [Authorize]
        public async Task<ActionResult<CommentLikeStatusDto>> GetLikeStatus(string commentId)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(new CommentLikeStatusDto { IsSuccess = false });
            }

            var status = await _commentLikeService.GetStatusAsync(commentId, userId);
            if (status == null)
            {
                return NotFound(new CommentLikeStatusDto { IsSuccess = false });
            }

            return Ok(status);
        }

        // POST: api/CommentLikes/toggle
        [HttpPost("toggle")]
        [Authorize]
        public async Task<ActionResult<CommentLikeResponseDto>> ToggleLike([FromBody] CommentLikeRequestDto request)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(new CommentLikeResponseDto
                {
                    IsSuccess = false,
                    Message = "User not authenticated"
                });
            }

            var result = await _commentLikeService.ToggleAsync(request.CommentId, userId);

            return result.Outcome == CommentLikeOutcome.CommentNotFound
                ? NotFound(result.Response)
                : Ok(result.Response);
        }
    }
}