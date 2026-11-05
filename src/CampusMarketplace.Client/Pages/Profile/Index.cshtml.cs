using CampusMarketplace.Client.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CampusMarketplace.Client.Pages.Profile
{
    // Entry point after sign-in: no profile yet means Create, an existing one means Edit.
    [Authorize]
    public class IndexModel(IUsersApi users) : PageModel
    {
        public bool NoAccess { get; private set; }

        public async Task<IActionResult> OnGet()
        {
            var me = await users.GetMe();
            if (me.IsNotFound)
            {
                return new RedirectToPageResult("/Profile/Create");
            }

            if (me.IsSuccess)
            {
                return new RedirectToPageResult("/Profile/Edit");
            }

            NoAccess = me.IsForbidden;
            return new PageResult();
        }
    }
}
