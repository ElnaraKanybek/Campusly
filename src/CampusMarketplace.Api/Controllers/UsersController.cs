using CampusMarketplace.Api.Authorization;
using Microsoft.AspNetCore.Authorization;
using CampusMarketplace.Api.Contracts;
using CampusMarketplace.Api.Services;
using CampusMarketplace.Domain.Entities;
using CampusMarketplace.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace CampusMarketplace.Api.Controllers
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
