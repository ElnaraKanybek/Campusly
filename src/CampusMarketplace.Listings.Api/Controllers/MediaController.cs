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
    public class MediaController(IMediaService service) : ControllerBase
    {
        [AllowAnonymous]
        [HttpGet("listings/{listingId:guid}")]
        [ProducesResponseType<List<MediaAssetItemDto>>(StatusCodes.Status200OK)]
        public async Task<ActionResult<List<MediaAssetItemDto>>> GetByListing(Guid listingId)
        {
            var assets = await service.GetByListing(listingId);
            return Ok(assets.Select(a => a.ToDto()).ToList());
        }

        [AllowAnonymous]
        [HttpGet("{id:guid}")]
        [ProducesResponseType<MediaAssetItemDto>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<MediaAssetItemDto>> Get(Guid id)
        {
            var asset = await service.GetById(id);
            if (asset is null)
            {
                return NotFound();
            }

            return Ok(asset.ToDto());
        }

        [AllowAnonymous]
        [HttpGet("{id:guid}/content")]
        [Produces("image/jpeg", "image/png", "image/webp")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetContent(Guid id)
        {
            var media = await service.OpenContent(id);
            if (media is null)
            {
                return NotFound();
            }

            return File(media.Content, media.Asset.ContentType);
        }

        // 403 is documented by the security filter (missing scope); the service also returns it for a caller who is not the seller.
        [Authorize(Policy = Scopes.ListingsWrite)]
        [HttpPost("listings/{listingId:guid}")]
        [Consumes("multipart/form-data")]
        [IgnoreAntiforgeryToken]
        [ProducesResponseType<MediaAssetItemDto>(StatusCodes.Status201Created)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        // IFormFile is bound from the form by [ApiController]; Swashbuckle rejects an explicit [FromForm] on it.
        public async Task<ActionResult<MediaAssetItemDto>> Upload(Guid listingId, IFormFile file)
        {
            try
            {
                var asset = await service.Upload(listingId, file);
                return CreatedAtAction(nameof(Get), new { id = asset.Id }, asset.ToDto());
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
        }

        [Authorize(Policy = Scopes.ListingsWrite)]
        [HttpPut("listings/{listingId:guid}/order")]
        [ProducesResponseType<List<MediaAssetItemDto>>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult<List<MediaAssetItemDto>>> Reorder(Guid listingId, ReorderRequest request)
        {
            try
            {
                var assets = await service.Reorder(listingId, request);
                return Ok(assets.Select(a => a.ToDto()).ToList());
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
        }
    }
}
