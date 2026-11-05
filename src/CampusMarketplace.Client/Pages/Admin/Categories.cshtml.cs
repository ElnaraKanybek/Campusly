using CampusMarketplace.Client.Api;
using CampusMarketplace.Client.Models;
using CampusMarketplace.Client.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CampusMarketplace.Client.Pages.Admin
{
    [Authorize]
    public class CategoriesModel(ICategoriesApi categories, IAccessTokenScopes scopes) : PageModel
    {
        public const string AdminScope = "catalog.admin";

        public List<CategoryItem> Items { get; private set; } = [];

        public string? Error { get; private set; }

        public bool NoAccess { get; private set; }

        public async Task<IActionResult> OnGet()
        {
            if (!await scopes.Has(AdminScope))
            {
                return Denied();
            }

            await Load();
            return new PageResult();
        }

        public async Task<IActionResult> OnPostCreate(string? name, string? description)
        {
            if (!await scopes.Has(AdminScope))
            {
                return Denied();
            }

            return await Handle(await categories.Create(new CreateCategoryBody(name ?? string.Empty, description ?? string.Empty)));
        }

        public async Task<IActionResult> OnPostRename(int id, string? name, string? description, bool isActive)
        {
            if (!await scopes.Has(AdminScope))
            {
                return Denied();
            }

            return await Handle(await categories.Update(id, new UpdateCategoryBody(name ?? string.Empty, description ?? string.Empty, isActive)));
        }

        public async Task<IActionResult> OnPostRetire(int id)
        {
            if (!await scopes.Has(AdminScope))
            {
                return Denied();
            }

            return await Handle(await categories.Retire(id));
        }

        // Success redirects (post/redirect/get); a 400/409 message is shown inline above the list.
        private async Task<IActionResult> Handle<T>(ApiResult<T> result)
        {
            if (result.IsSuccess)
            {
                return new RedirectToPageResult("/Admin/Categories");
            }

            if (result.IsForbidden)
            {
                return Denied();
            }

            Error = result.Error ?? (result.IsNotFound ? "That category no longer exists." : "The change could not be saved. Please try again.");
            await Load();
            return new PageResult();
        }

        private async Task Load()
        {
            var all = await categories.GetAll();
            if (all.IsForbidden)
            {
                NoAccess = true;
                return;
            }

            Items = (all.Value ?? []).OrderBy(c => c.Name).ToList();
        }

        private PageResult Denied()
        {
            NoAccess = true;
            return new PageResult { StatusCode = StatusCodes.Status403Forbidden };
        }
    }
}
