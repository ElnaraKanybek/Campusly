using CampusMarketplace.Client.Api;
using CampusMarketplace.Client.Models;
using CampusMarketplace.Client.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CampusMarketplace.Client.Pages.Listings
{
    // The class-level limit also caps the photo upload handler, so a huge body is refused before it is buffered.
    [RequestSizeLimit(PhotoRequestLimit)]
    [Authorize]
    public class EditModel(IListingsApi listings, IAvailabilityApi availability, IMediaApi media, ApiLocation location, MediaLimits limits) : PageModel
    {
        public const long PhotoRequestLimit = 6 * 1024 * 1024;

        [BindProperty(SupportsGet = true)]
        public Guid Id { get; set; }

        [BindProperty]
        public ListingForm Form { get; set; } = new();

        public string? Error { get; private set; }

        public bool NoAccess { get; private set; }

        public bool Sold { get; private set; }

        public MediaLimits Limits => limits;

        public IReadOnlyList<PhotoView> Photos { get; private set; } = [];

        // When the current photos cannot be loaded the seller must not start from an empty list: the manager stays off.
        public bool PhotosUnavailable { get; private set; }

        public async Task<IActionResult> OnGet()
        {
            var listing = await listings.Get(Id);
            if (!listing.IsSuccess || listing.Value is null)
            {
                return new NotFoundResult();
            }

            Form = ListingForm.From(listing.Value);
            Sold = await IsSold();
            await LoadPhotos();
            return new PageResult();
        }

        public async Task<IActionResult> OnPost()
        {
            Error = Form.MissingFieldMessage();
            if (Error is not null)
            {
                return new PageResult();
            }

            // The API decides who may edit (403) and whether it is sold (409); this page just reports it.
            var result = await listings.Update(Id, Form.ToUpdate());
            if (result.IsSuccess)
            {
                return new RedirectToPageResult("/Listings/Detail", new { id = Id });
            }

            if (result.IsNotFound)
            {
                return new NotFoundResult();
            }

            if (result.IsForbidden)
            {
                NoAccess = true;
                return new PageResult();
            }

            if (result.IsConflict)
            {
                Sold = true;
                Error = result.Error ?? "This listing has been sold and can no longer be edited.";
                return new PageResult();
            }

            Error = result.Error ?? "We could not save your changes. Please try again.";
            return new PageResult();
        }

        // Photo handlers. The browser script calls these, and they forward to the API with the signed-in user's token;
        // the token itself never reaches the browser. The API decides who owns the listing (403) and what is valid (400).

        public async Task<IActionResult> OnPostUpload(IFormFile? file)
        {
            if (file is null || file.Length == 0)
            {
                return Failure(400, "Choose an image to upload.");
            }

            try
            {
                await using var content = file.OpenReadStream();
                var result = await media.Upload(Id, file.FileName, file.ContentType, content);
                return result.IsSuccess && result.Value is { } item ? Ok(new { item = ToPhoto(item) }) : Failure(result);
            }
            catch (ApiUnauthorizedException)
            {
                return SignIn();
            }
        }

        public async Task<IActionResult> OnPostReorder([FromBody] ReorderBody? body)
        {
            if (body?.OrderedIds is null)
            {
                return Failure(400, "Send the order of the photos.");
            }

            try
            {
                var result = await media.Reorder(Id, body.OrderedIds);
                return result.IsSuccess && result.Value is { } items
                    ? Ok(new { items = items.OrderBy(i => i.DisplayOrder).Select(ToPhoto) })
                    : Failure(result);
            }
            catch (ApiUnauthorizedException)
            {
                return SignIn();
            }
        }

        public async Task<IActionResult> OnPostDelete(Guid photoId)
        {
            try
            {
                var result = await media.Delete(photoId);

                // A photo that is already gone is the outcome the seller asked for.
                return result.IsSuccess || result.IsNotFound ? Ok(new { }) : Failure(result);
            }
            catch (ApiUnauthorizedException)
            {
                return SignIn();
            }
        }

        private async Task LoadPhotos()
        {
            var result = await media.GetByListing(Id);
            PhotosUnavailable = !(result.IsSuccess && result.Value is not null);
            Photos = PhotosUnavailable ? [] : result.Value!.OrderBy(i => i.DisplayOrder).Select(ToPhoto).ToList();
        }

        private PhotoView ToPhoto(MediaItem item)
        {
            return new PhotoView(item.Id, location.Resolve(item.ContentUrl), item.OriginalFileName);
        }

        private static JsonResult Ok(object body)
        {
            return new JsonResult(body);
        }

        private static JsonResult Failure(int status, string message)
        {
            return new JsonResult(new { error = message }) { StatusCode = status };
        }

        private static JsonResult Failure<T>(ApiResult<T> result)
        {
            if (result.IsUnavailable)
            {
                return Failure(503, ApiClient.UnavailableMessage);
            }

            return result.Status switch
            {
                400 => Failure(400, result.Error ?? "The photo was rejected."),
                403 => Failure(403, "This is not your listing, so you cannot change its photos."),
                404 => Failure(404, "This listing or photo no longer exists."),
                _ => Failure(500, "The photo could not be saved. Please try again.")
            };
        }

        // A script cannot follow the usual sign-in redirect (it would receive the sign-in page), so it is told where to go.
        private JsonResult SignIn()
        {
            return new JsonResult(new { error = "Please sign in again.", signInUrl = "/signin?returnUrl=" + Uri.EscapeDataString($"/listings/{Id}/edit") }) { StatusCode = 401 };
        }

        private async Task<bool> IsSold()
        {
            var result = await availability.GetBatch([Id]);
            return result.IsSuccess && result.Value is { } items && items.Any(i => i.ListingId == Id && i.Status == "Sold");
        }
    }

    public sealed record PhotoView(Guid Id, string Url, string Name);
}
