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
    public class SearchController(ISearchService service) : ControllerBase
    {
        [AllowAnonymous]
        [HttpGet]
        public async Task<ActionResult<PagedResultDto<SearchResultItemDto>>> Get(
            [FromQuery] string? q,
            [FromQuery] decimal? minPrice,
            [FromQuery] decimal? maxPrice,
            [FromQuery] string? condition,
            [FromQuery] int? categoryId,
            [FromQuery] string? campus,
            [FromQuery] string sort = "newest",
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            try
            {
                var request = new SearchListingsRequest(q, minPrice, maxPrice, condition, categoryId, campus, sort, page, pageSize);
                var result = await service.Search(request);
                return Ok(result.ToSearchResultDto());
            }
            catch (InvalidOperationException exception)
            {
                return BadRequest(new { error = exception.Message });
            }
            catch (FilterValidationFailedException exception)
            {
                return BadRequest(new { error = exception.Message, errors = exception.Errors });
            }
            catch (DependencyUnavailableException exception)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = exception.Message });
            }
        }
    }
}
