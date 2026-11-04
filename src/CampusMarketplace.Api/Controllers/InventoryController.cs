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
    public class InventoryController(IInventoryService service) : ControllerBase
    {
        [AllowAnonymous]
        [HttpGet("{listingId:guid}")]
        public async Task<ActionResult<AvailabilityItemDto>> Get(Guid listingId)
        {
            var item = await service.GetById(listingId);
            if (item is null)
            {
                return NotFound();
            }

            return Ok(item.ToDto());
        }

        [Authorize(Policy = Scopes.InventoryWrite)]
        [HttpPost]
        public async Task<ActionResult<AvailabilityItemDto>> Post(CreateAvailabilityRequest request)
        {
            try
            {
                var item = await service.Create(request);
                return CreatedAtAction(nameof(Get), new { listingId = item.ListingId }, item.ToDto());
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

        [AllowAnonymous]
        [HttpPost("batch")]
        public async Task<ActionResult<List<AvailabilityItemDto>>> Batch(BatchAvailabilityRequest request)
        {
            try
            {
                var items = await service.GetBatch(request);
                return Ok(items.Select(i => i.ToDto()).ToList());
            }
            catch (InvalidOperationException exception)
            {
                return BadRequest(new { error = exception.Message });
            }
        }

        [Authorize(Policy = Scopes.InventoryWrite)]
        [HttpPost("{listingId:guid}/reserve")]
        public async Task<ActionResult<AvailabilityItemDto>> Reserve(Guid listingId, ReserveRequest request)
        {
            try
            {
                var item = await service.Reserve(listingId, request);
                if (item is null)
                {
                    return NotFound();
                }

                return Ok(item.ToDto());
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

        [Authorize(Policy = Scopes.InventoryWrite)]
        [HttpPost("{listingId:guid}/release")]
        public async Task<ActionResult<AvailabilityItemDto>> Release(Guid listingId)
        {
            try
            {
                var item = await service.Release(listingId);
                if (item is null)
                {
                    return NotFound();
                }

                return Ok(item.ToDto());
            }
            catch (ForbiddenException exception)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { error = exception.Message });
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

        [Authorize(Policy = Scopes.InventoryWrite)]
        [HttpPost("{listingId:guid}/sell")]
        public async Task<ActionResult<AvailabilityItemDto>> Sell(Guid listingId)
        {
            try
            {
                var item = await service.Sell(listingId);
                if (item is null)
                {
                    return NotFound();
                }

                return Ok(item.ToDto());
            }
            catch (ForbiddenException exception)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { error = exception.Message });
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

        [AllowAnonymous]
        [HttpGet("{listingId:guid}/history")]
        public async Task<ActionResult<List<AvailabilityHistoryDto>>> History(Guid listingId)
        {
            var history = await service.History(listingId);
            if (history is null)
            {
                return NotFound();
            }

            return Ok(history.Select(h => h.ToDto()).ToList());
        }

        [Authorize(Policy = Scopes.CatalogAdmin)]
        [HttpDelete("{listingId:guid}")]
        public async Task<IActionResult> Delete(Guid listingId)
        {
            var deleted = await service.Delete(listingId);
            if (!deleted)
            {
                return NotFound();
            }

            return NoContent();
        }
    }
}
