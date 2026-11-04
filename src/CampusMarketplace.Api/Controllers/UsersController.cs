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
        [HttpGet]
        public async Task<ActionResult<List<UserItemDto>>> Get([FromQuery] string? email)
        {
            var users = await service.GetAll(email);
            return Ok(users.Select(u => u.ToDto()).ToList());
        }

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
        }

        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> Delete(Guid id)
        {
            var deleted = await service.Delete(id);
            if (!deleted)
            {
                return NotFound();
            }

            return NoContent();
        }
    }
}
