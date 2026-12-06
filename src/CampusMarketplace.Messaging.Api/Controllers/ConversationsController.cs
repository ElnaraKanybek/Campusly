using CampusMarketplace.Messaging.Api.Authorization;
using Microsoft.AspNetCore.Authorization;
using CampusMarketplace.Messaging.Api.Contracts;
using CampusMarketplace.Messaging.Api.Services;
using CampusMarketplace.Messaging.Domain.Entities;
using CampusMarketplace.Messaging.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace CampusMarketplace.Messaging.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ConversationsController(IConversationService service) : ControllerBase
    {
        [Authorize(Policy = Scopes.MessagesRead)]
        [HttpGet]
        public async Task<ActionResult<List<ConversationItemDto>>> Get()
        {
            try
            {
                var conversations = await service.GetForUser();
                return Ok(conversations.Select(c => c.ToDto()).ToList());
            }
            catch (UnauthorizedAccessException exception)
            {
                return Unauthorized(new { error = exception.Message });
            }
        }

        [Authorize(Policy = Scopes.MessagesRead)]
        [HttpGet("{id:guid}")]
        public async Task<ActionResult<ConversationItemDto>> Get(Guid id)
        {
            try
            {
                var conversation = await service.GetById(id);
                if (conversation is null)
                {
                    return NotFound();
                }

                return Ok(conversation.ToDto());
            }
            catch (ForbiddenException exception)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { error = exception.Message });
            }
            catch (UnauthorizedAccessException exception)
            {
                return Unauthorized(new { error = exception.Message });
            }
        }

        [Authorize(Policy = Scopes.MessagesWrite)]
        [HttpPost]
        public async Task<ActionResult<ConversationItemDto>> Post(StartConversationRequest request)
        {
            try
            {
                var (conversation, created) = await service.Start(request);
                if (!created)
                {
                    return Ok(conversation.ToDto());
                }

                return CreatedAtAction(nameof(Get), new { id = conversation.Id }, conversation.ToDto());
            }
            catch (InvalidOperationException exception)
            {
                return BadRequest(new { error = exception.Message });
            }
            catch (NotFoundException exception)
            {
                return NotFound(new { error = exception.Message });
            }
            catch (ConflictException exception)
            {
                return Conflict(new { error = exception.Message });
            }
            catch (ForbiddenException exception)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { error = exception.Message });
            }
            catch (UnauthorizedAccessException exception)
            {
                return Unauthorized(new { error = exception.Message });
            }
            catch (DependencyUnavailableException exception)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = exception.Message });
            }
        }

        [Authorize(Policy = Scopes.MessagesRead)]
        [HttpGet("{id:guid}/messages")]
        public async Task<ActionResult<List<MessageItemDto>>> Messages(Guid id, [FromQuery] int page = 1, [FromQuery] int pageSize = 50)
        {
            try
            {
                var messages = await service.Messages(id, page, pageSize);
                if (messages is null)
                {
                    return NotFound();
                }

                return Ok(messages.Select(m => m.ToDto()).ToList());
            }
            catch (InvalidOperationException exception)
            {
                return BadRequest(new { error = exception.Message });
            }
            catch (ForbiddenException exception)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { error = exception.Message });
            }
            catch (UnauthorizedAccessException exception)
            {
                return Unauthorized(new { error = exception.Message });
            }
        }

        [Authorize(Policy = Scopes.MessagesWrite)]
        [HttpPost("{id:guid}/messages")]
        public async Task<ActionResult<MessageItemDto>> Send(Guid id, SendMessageRequest request)
        {
            try
            {
                var message = await service.Send(id, request);
                if (message is null)
                {
                    return NotFound();
                }

                return StatusCode(StatusCodes.Status201Created, message.ToDto());
            }
            catch (InvalidOperationException exception)
            {
                return BadRequest(new { error = exception.Message });
            }
            catch (ForbiddenException exception)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { error = exception.Message });
            }
            catch (UnauthorizedAccessException exception)
            {
                return Unauthorized(new { error = exception.Message });
            }
        }

        [Authorize(Policy = Scopes.MessagesWrite)]
        [HttpPost("{id:guid}/read")]
        public async Task<IActionResult> MarkRead(Guid id)
        {
            try
            {
                var found = await service.MarkRead(id);
                if (!found)
                {
                    return NotFound();
                }

                return NoContent();
            }
            catch (ForbiddenException exception)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { error = exception.Message });
            }
            catch (UnauthorizedAccessException exception)
            {
                return Unauthorized(new { error = exception.Message });
            }
        }
    }
}
