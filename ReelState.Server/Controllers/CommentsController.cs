using System.Collections.Generic;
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
    public class CommentsController : ControllerBase
    {
        private readonly ICommentService _commentService;

        public CommentsController(ICommentService commentService)
        {
            _commentService = commentService;
        }

        // GET: api/Comments/property/{propertyId}
        [HttpGet("property/{propertyId}")]
        [AllowAnonymous]
        public async Task<ActionResult<IEnumerable<CommentResponseDto>>> GetPropertyComments(string propertyId)
        {
            var comments = await _commentService.GetForPropertyAsync(propertyId, CurrentUserIdOrNull());
            return Ok(comments);
        }

        // POST: api/Comments
        [HttpPost]
        [Authorize]
        public async Task<ActionResult<CommentResponseDto>> PostComment([FromBody] CommentCreateDto commentDto)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized("User not authenticated");
            }

            var result = await _commentService.CreateAsync(commentDto, userId);
            if (result.Outcome == CommentOutcome.PropertyNotFound)
            {
                return NotFound("Property not found");
            }

            return CreatedAtAction("GetComment", new { id = result.Comment!.Id }, result.Comment);
        }

        // GET: api/Comments/{id}
        [HttpGet("{id}")]
        [AllowAnonymous]
        public async Task<ActionResult<CommentResponseDto>> GetComment(string id)
        {
            var comment = await _commentService.GetByIdAsync(id, CurrentUserIdOrNull());
            if (comment == null)
            {
                return NotFound();
            }

            return comment;
        }

        // DELETE: api/Comments/{id}
        [HttpDelete("{id}")]
        [Authorize]
        public async Task<IActionResult> DeleteComment(string id)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            var outcome = await _commentService.DeleteAsync(id, userId);

            return outcome switch
            {
                CommentOutcome.CommentNotFound => NotFound(),
                // Forbid() with no argument: a string passed to Forbid() is read as an authentication scheme name, not a message.
                CommentOutcome.NotOwner => Forbid(),
                _ => NoContent()
            };
        }

        // The logged-in user's id, or null for anonymous visitors.
        private string? CurrentUserIdOrNull()
        {
            return User.Identity?.IsAuthenticated == true
                ? User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                : null;
        }
    }
}
