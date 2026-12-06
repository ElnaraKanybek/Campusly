using CampusMarketplace.Catalog.Api.Authorization;
using Microsoft.AspNetCore.Authorization;
using CampusMarketplace.Catalog.Api.Contracts;
using CampusMarketplace.Catalog.Api.Services;
using CampusMarketplace.Catalog.Domain.Entities;
using CampusMarketplace.Catalog.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace CampusMarketplace.Catalog.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class UsersController(IUserService service) : ControllerBase
    {
        [Authorize(Policy = Scopes.UsersRead)]
        [HttpGet]
        public async Task<ActionResult<List<UserItemDto>>> Get([FromQuery] string? email)
        {
            var users = await service.GetAll(email);
            return Ok(users.Select(u => u.ToDto()).ToList());
        }

        [Authorize(Policy = Scopes.UsersRead)]
        [HttpGet("me")]
        public async Task<ActionResult<UserItemDto>> Me()
        {
            try
            {
                var user = await service.RequireCurrent();
                return Ok(user.ToDto());
            }
            catch (NotFoundException exception)
            {
                return NotFound(new { error = exception.Message });
            }
        }

        [Authorize(Policy = Scopes.UsersRead)]
        [HttpGet("{id:guid}")]
        public async Task<ActionResult<UserItemDto>> Get(Guid id)
        {
            var user = await service.GetById(id);
            if (user is null)
            {
                return NotFound();
            }

            return Ok(user.ToDto());
        }

        // Picture routes act on the caller only: there is no id to change, and the token `sub` picks the profile.
        // The picture is private; it is never served to anyone but its owner.
        [Authorize(Policy = Scopes.UsersWrite)]
        [HttpPut("me/picture")]
        [Consumes("multipart/form-data")]
        [IgnoreAntiforgeryToken]
        [RequestSizeLimit(4 * 1024 * 1024)]
        [ProducesResponseType<UserItemDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
        public async Task<ActionResult<UserItemDto>> SetPicture(IFormFile file)
        {
            try
            {
                var user = await service.SetProfilePicture(file);
                return Ok(user.ToDto());
            }
            catch (InvalidOperationException exception)
            {
                return BadRequest(new { error = exception.Message });
            }
            catch (NotFoundException exception)
            {
                return NotFound(new { error = exception.Message });
            }
            catch (DependencyUnavailableException exception)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = exception.Message });
            }
        }

        [Authorize(Policy = Scopes.UsersRead)]
        [HttpGet("me/picture")]
        // application/json stays listed so the { error } bodies on 404 and 503 are not turned into 406.
        [Produces("image/jpeg", "image/png", "image/webp", "application/json")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
        public async Task<IActionResult> GetPicture()
        {
            try
            {
                var picture = await service.OpenProfilePicture();
                if (picture is null)
                {
                    return NotFound(new { error = "You have no profile picture." });
                }

                // Private data: shared caches must not keep it, and the browser must not guess another type.
                Response.Headers.CacheControl = "private, no-store";
                Response.Headers.XContentTypeOptions = "nosniff";
                return File(picture.Content, picture.ContentType);
            }
            catch (NotFoundException exception)
            {
                return NotFound(new { error = exception.Message });
            }
            catch (DependencyUnavailableException exception)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = exception.Message });
            }
        }

        [Authorize(Policy = Scopes.UsersWrite)]
        [HttpDelete("me/picture")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> DeletePicture()
        {
            try
            {
                var removed = await service.RemoveProfilePicture();
                if (!removed)
                {
                    return NotFound(new { error = "You have no profile picture." });
                }

                return NoContent();
            }
            catch (NotFoundException exception)
            {
                return NotFound(new { error = exception.Message });
            }
        }

        [AllowAnonymous]
        [HttpGet("{id:guid}/summary")]
        public async Task<ActionResult<UserSummaryDto>> Summary(Guid id)
        {
            var user = await service.GetById(id);
            if (user is null)
            {
                return NotFound();
            }

            return Ok(user.ToSummaryDto());
        }

        [Authorize(Policy = Scopes.UsersWrite)]
        [HttpPost]
        public async Task<ActionResult<UserItemDto>> Post(CreateUserRequest request)
        {
            try
            {
                var user = await service.Create(request);
                return CreatedAtAction(nameof(Get), new { id = user.Id }, user.ToDto());
            }
            catch (InvalidOperationException exception)
            {
                return BadRequest(new { error = exception.Message });
            }
            catch (ConflictException exception)
            {
                return Conflict(new { error = exception.Message });
            }
            catch (UnauthorizedAccessException exception)
            {
                return Unauthorized(new { error = exception.Message });
            }
        }

        [Authorize(Policy = Scopes.UsersWrite)]
        [HttpPut("{id:guid}")]
        public async Task<ActionResult<UserItemDto>> Update(Guid id, UpdateUserRequest request)
        {
            try
            {
                var user = await service.Update(id, request);
                if (user is null)
                {
                    return NotFound();
                }

                return Ok(user.ToDto());
            }
            catch (InvalidOperationException exception)
            {
                return BadRequest(new { error = exception.Message });
            }
            catch (ForbiddenException exception)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { error = exception.Message });
            }
        }

        [Authorize(Policy = Scopes.UsersWrite)]
        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> Delete(Guid id)
        {
            try
            {
                var deleted = await service.Delete(id);
                if (!deleted)
                {
                    return NotFound();
                }

                return NoContent();
            }
            catch (ForbiddenException exception)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { error = exception.Message });
            }
        }
    }
}
