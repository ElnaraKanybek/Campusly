using CampusMarketplace.Listings.Api.Authorization;
using Microsoft.AspNetCore.Authorization;
using CampusMarketplace.Listings.Api.Contracts;
using CampusMarketplace.Listings.Api.Services;
using CampusMarketplace.Listings.Domain.Entities;
using CampusMarketplace.Listings.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace CampusMarketplace.Listings.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ListingsController(IListingService service) : ControllerBase
    {
        [AllowAnonymous]
        [HttpGet]
        public async Task<ActionResult<List<ListingItemDto>>> Get([FromQuery] Guid? sellerId, [FromQuery] int? categoryId, [FromQuery] string? campus)
        {
            var listings = await service.GetAll(sellerId, categoryId, campus);
            return Ok(listings.Select(l => l.ToDto()).ToList());
        }

        [AllowAnonymous]
        [HttpGet("{id:guid}")]
        [ProducesResponseType<ListingItemDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ListingItemDto>> Get(Guid id)
        {
            var listing = await service.GetById(id);
            if (listing is null)
            {
                return NotFound();
            }

            return Ok(listing.ToDto());
        }

        [Authorize(Policy = Scopes.ListingsWrite)]
        [HttpPost]
        [ProducesResponseType<ListingItemDto>(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ListingItemDto>> Post(CreateListingRequest request)
        {
            try
            {
                var listing = await service.Create(request);
                return CreatedAtAction(nameof(Get), new { id = listing.Id }, listing.ToDto());
            }
            catch (InvalidOperationException exception)
            {
                return BadRequest(new { error = exception.Message });
            }
            catch (NotFoundException exception)
            {
                return NotFound(new { error = exception.Message });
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

        [Authorize(Policy = Scopes.ListingsWrite)]
        [HttpPut("{id:guid}")]
        [ProducesResponseType<ListingItemDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<ActionResult<ListingItemDto>> Update(Guid id, UpdateListingRequest request)
        {
            try
            {
                var listing = await service.Update(id, request);
                if (listing is null)
                {
                    return NotFound();
                }

                return Ok(listing.ToDto());
            }
            catch (InvalidOperationException exception)
            {
                return BadRequest(new { error = exception.Message });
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
            catch (DependencyUnavailableException exception)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = exception.Message });
            }
        }

        [Authorize(Policy = Scopes.ListingsWrite)]
        [HttpDelete("{id:guid}")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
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
            catch (UnauthorizedAccessException exception)
            {
                return Unauthorized(new { error = exception.Message });
            }
        }
    }
}
