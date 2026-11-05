using CampusMarketplace.Client.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CampusMarketplace.Client.Pages.Listings
{
    [Authorize]
    public class EditModel(IListingsApi listings, IAvailabilityApi availability) : PageModel
    {
        [BindProperty(SupportsGet = true)]
        public Guid Id { get; set; }

        [BindProperty]
        public ListingForm Form { get; set; } = new();

        public string? Error { get; private set; }

        public bool NoAccess { get; private set; }

        public bool Sold { get; private set; }

        public async Task<IActionResult> OnGet()
        {
            var listing = await listings.Get(Id);
            if (!listing.IsSuccess || listing.Value is null)
            {
                return new NotFoundResult();
            }

            Form = ListingForm.From(listing.Value);
            Sold = await IsSold();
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

        private async Task<bool> IsSold()
        {
            var result = await availability.GetBatch([Id]);
            return result.IsSuccess && result.Value is { } items && items.Any(i => i.ListingId == Id && i.Status == "Sold");
        }
    }
}
