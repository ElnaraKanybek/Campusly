using CampusMarketplace.Client.Api;
using CampusMarketplace.Client.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CampusMarketplace.Client.Pages.Profile
{
    [Authorize]
    public class EditModel(IUsersApi users) : PageModel
    {
        [BindProperty]
        public ProfileForm Form { get; set; } = new();

        [BindProperty(SupportsGet = true)]
        public bool Created { get; set; }

        [BindProperty(SupportsGet = true)]
        public bool Exists { get; set; }

        [BindProperty(SupportsGet = true)]
        public bool Saved { get; set; }

        public string? Email { get; private set; }

        public string? Error { get; private set; }

        public bool NoAccess { get; private set; }

        public async Task<IActionResult> OnGet()
        {
            var me = await users.GetMe();
            if (me.IsNotFound)
            {
                return new RedirectToPageResult("/Profile/Create");
            }

            if (!me.IsSuccess)
            {
                NoAccess = me.IsForbidden;
                Error = me.IsForbidden ? null : "We could not load your profile. Please try again.";
                return new PageResult();
            }

            Email = me.Value!.Email;
            Form = ToForm(me.Value);
            return new PageResult();
        }

        public async Task<IActionResult> OnPost()
        {
            // The id always comes from the signed-in caller's own profile, never from the request.
            var me = await users.GetMe();
            if (me.IsNotFound)
            {
                return new RedirectToPageResult("/Profile/Create");
            }

            if (!me.IsSuccess)
            {
                NoAccess = me.IsForbidden;
                Error = me.IsForbidden ? null : "We could not load your profile. Please try again.";
                return new PageResult();
            }

            Email = me.Value!.Email;
            var result = await users.Update(me.Value.Id, new UpdateUserBody(
                Form.FirstName ?? string.Empty,
                Form.LastName ?? string.Empty,
                Form.Campus ?? string.Empty,
                Form.PhoneNumber,
                Form.Bio));

            if (result.IsSuccess)
            {
                return new RedirectToPageResult("/Profile/Edit", new { saved = true });
            }

            NoAccess = result.IsForbidden;
            Error = result.IsForbidden ? null : result.Error ?? "We could not save your changes. Please try again.";
            return new PageResult();
        }

        private static ProfileForm ToForm(UserItem user)
        {
            return new ProfileForm
            {
                FirstName = user.FirstName,
                LastName = user.LastName,
                Campus = user.Campus,
                PhoneNumber = user.PhoneNumber,
                Bio = user.Bio
            };
        }
    }
}
