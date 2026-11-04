using CampusMarketplace.Api.Authorization;
using Microsoft.AspNetCore.Authorization;
using CampusMarketplace.Api.Contracts;
using CampusMarketplace.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusMarketplace.Api.Controllers
{
    // Browse filters are public: a missing or bad token must never block them.
    [ApiController]
    [AllowAnonymous]
    [Route("api/[controller]")]
    public class FiltersController(IFilterService service) : ControllerBase
    {
        [AllowAnonymous]
        [HttpGet("options")]
        public async Task<ActionResult<FilterOptionsDto>> Options()
        {
            var options = await service.GetOptions();
            return Ok(options.ToDto());
        }

        [AllowAnonymous]
        [HttpGet("conditions")]
        public async Task<ActionResult<List<FilterOptionItemDto>>> Conditions()
        {
            var conditions = await service.GetConditions();
            return Ok(conditions.Select(o => o.ToDto()).ToList());
        }

        [AllowAnonymous]
        [HttpGet("campuses")]
        public async Task<ActionResult<List<FilterOptionItemDto>>> Campuses()
        {
            var campuses = await service.GetCampuses();
            return Ok(campuses.Select(o => o.ToDto()).ToList());
        }

        [AllowAnonymous]
        [HttpGet("price-ranges")]
        public async Task<ActionResult<List<PriceRangeItemDto>>> PriceRanges()
        {
            var priceRanges = await service.GetPriceRanges();
            return Ok(priceRanges.Select(p => p.ToDto()).ToList());
        }

        [AllowAnonymous]
        [HttpPost("validate")]
        public async Task<ActionResult<FilterValidationDto>> Validate(FilterCriteriaRequest request)
        {
            var result = await service.ValidateCriteria(request);
            return Ok(result.ToDto());
        }
    }
}
