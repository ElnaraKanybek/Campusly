using CampusMarketplace.Client.Api;
using CampusMarketplace.Client.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CampusMarketplace.Client.Pages.Profile
{
    [Authorize]
    public class CreateModel(IUsersApi users) : PageModel
    {
        [BindProperty]
        public ProfileForm Form { get; set; } = new();

        public string? Error { get; private set; }

        public bool NoAccess { get; private set; }

        public async Task<IActionResult> OnGet()
        {
            // Someone who already has a profile has nothing to create.
            var me = await users.GetMe();
            return me.IsSuccess ? new RedirectToPageResult("/Profile/Edit") : new PageResult();
        }

        public async Task<IActionResult> OnPost()
        {
            // Only the editable fields are sent: the API takes the email and the user id from the token.
            var result = await users.Create(new CreateUserBody(
                Form.FirstName ?? string.Empty,
                Form.LastName ?? string.Empty,
                Form.Campus ?? string.Empty,
                Form.PhoneNumber,
                Form.Bio));

            if (result.IsSuccess)
            {
                return new RedirectToPageResult("/Profile/Edit", new { created = true });
            }

            if (result.IsConflict)
            {
                return new RedirectToPageResult("/Profile/Edit", new { exists = true });
            }

            NoAccess = result.IsForbidden;
            Error = result.IsForbidden ? null : result.Error ?? "We could not create your profile. Please try again.";
            return new PageResult();
        }
    }
}
