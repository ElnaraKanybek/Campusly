using CampusMarketplace.Client.Api;
using CampusMarketplace.Client.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CampusMarketplace.Client.Pages.Profile
{
    [Authorize]
    // 2 MiB picture plus multipart overhead; the API enforces the exact limit.
    [RequestSizeLimit(PictureRequestLimit)]
    public class EditModel(IUsersApi users) : PageModel
    {
        public const long PictureRequestLimit = 3 * 1024 * 1024;

        [BindProperty]
        public ProfileForm Form { get; set; } = new();

        [BindProperty(SupportsGet = true)]
        public bool Created { get; set; }

        [BindProperty(SupportsGet = true)]
        public bool Exists { get; set; }

        [BindProperty(SupportsGet = true)]
        public bool Saved { get; set; }

        [BindProperty(SupportsGet = true)]
        public bool PictureChanged { get; set; }

        public bool HasPicture { get; private set; }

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
            HasPicture = me.Value.HasProfilePicture;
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

        public async Task<IActionResult> OnGetPicture()
        {
            var picture = await users.GetPicture();
            if (!picture.IsSuccess || picture.Value is not { } content)
            {
                return NotFound();
            }

            Response.Headers.CacheControl = "private, no-store";
            Response.Headers.XContentTypeOptions = "nosniff";
            return File(content.Bytes, content.ContentType);
        }

        public async Task<IActionResult> OnPostPicture(IFormFile? picture)
        {
            if (picture is null || picture.Length == 0)
            {
                return await ShowPictureError("Choose an image to upload.");
            }

            await using var stream = picture.OpenReadStream();
            var result = await users.UploadPicture(picture.FileName, picture.ContentType, stream);
            return result.IsSuccess
                ? new RedirectToPageResult("/Profile/Edit", new { pictureChanged = true })
                : await ShowPictureError(result.Error ?? "We could not upload your picture. Please try again.");
        }

        public async Task<IActionResult> OnPostRemovePicture()
        {
            var result = await users.DeletePicture();
            return result.IsSuccess || result.IsNotFound
                ? new RedirectToPageResult("/Profile/Edit", new { pictureChanged = true })
                : await ShowPictureError(result.Error ?? "We could not remove your picture. Please try again.");
        }

        private async Task<IActionResult> ShowPictureError(string message)
        {
            var me = await users.GetMe();
            if (!me.IsSuccess)
            {
                return new RedirectToPageResult("/Profile/Create");
            }

            Email = me.Value!.Email;
            HasPicture = me.Value.HasProfilePicture;
            Form = ToForm(me.Value);
            Error = message;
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
