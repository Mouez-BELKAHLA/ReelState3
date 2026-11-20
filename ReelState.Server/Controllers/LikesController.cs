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
    public class LikesController : ControllerBase
    {
        private readonly ILikeService _likeService;

        public LikesController(ILikeService likeService)
        {
            _likeService = likeService;
        }

        // GET: api/Likes/status/{propertyId}
        [HttpGet("status/{propertyId}")]
        [Authorize]
        public async Task<ActionResult<LikeStatusDto>> GetLikeStatus(string propertyId)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(new LikeStatusDto { IsSuccess = false });
            }

            var status = await _likeService.GetStatusAsync(propertyId, userId);
            if (status == null)
            {
                return NotFound(new LikeStatusDto { IsSuccess = false });
            }

            return Ok(status);
        }

        // POST: api/Likes/toggle
        [HttpPost("toggle")]
        [Authorize]
        public async Task<ActionResult<LikeResponseDto>> ToggleLike([FromBody] LikeRequestDto request)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(new LikeResponseDto
                {
                    IsSuccess = false,
                    Message = "User not authenticated"
                });
            }

            var result = await _likeService.ToggleAsync(request.PropertyId, userId);

            return result.Outcome switch
            {
                LikeOutcome.PropertyNotFound => NotFound(result.Response),
                LikeOutcome.Failed => BadRequest(result.Response),
                _ => Ok(result.Response)
            };
        }
    }
}