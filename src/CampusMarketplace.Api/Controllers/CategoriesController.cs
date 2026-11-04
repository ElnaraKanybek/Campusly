using CampusMarketplace.Api.Authorization;
using CampusMarketplace.Api.Contracts;
using CampusMarketplace.Api.Services;
using CampusMarketplace.Domain.Entities;
using CampusMarketplace.Domain.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusMarketplace.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class CategoriesController(ICategoryService service) : ControllerBase
    {
        [AllowAnonymous]
        [HttpGet]
        public async Task<ActionResult<List<CategoryItemDto>>> Get([FromQuery] bool includeInactive = false)
        {
            var categories = await service.GetAll(includeInactive);
            return Ok(categories.Select(c => c.ToDto()).ToList());
        }

        [AllowAnonymous]
        [HttpGet("{id:int}")]
        public async Task<ActionResult<CategoryItemDto>> Get(int id)
        {
            var category = await service.GetById(id);
            if (category is null)
            {
                return NotFound();
            }

            return Ok(category.ToDto());
        }

        [Authorize(Policy = Scopes.CatalogAdmin)]
        [HttpPost]
        public async Task<ActionResult<CategoryItemDto>> Post(CreateCategoryRequest request)
        {
            try
            {
                var category = await service.Create(request);
                return CreatedAtAction(nameof(Get), new { id = category.Id }, category.ToDto());
            }
            catch (InvalidOperationException exception)
            {
                return BadRequest(new { error = exception.Message });
            }
            catch (ConflictException exception)
            {
                return Conflict(new { error = exception.Message });
            }
        }

        [Authorize(Policy = Scopes.CatalogAdmin)]
        [HttpPut("{id:int}")]
        public async Task<ActionResult<CategoryItemDto>> Update(int id, UpdateCategoryRequest request)
        {
            try
            {
                var category = await service.Update(id, request);
                if (category is null)
                {
                    return NotFound();
                }

                return Ok(category.ToDto());
            }
            catch (InvalidOperationException exception)
            {
                return BadRequest(new { error = exception.Message });
            }
            catch (ConflictException exception)
            {
                return Conflict(new { error = exception.Message });
            }
        }

        [Authorize(Policy = Scopes.CatalogAdmin)]
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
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
