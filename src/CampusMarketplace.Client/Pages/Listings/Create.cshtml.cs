using CampusMarketplace.Client.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CampusMarketplace.Client.Pages.Listings
{
    [Authorize]
    public class CreateModel(IListingsApi listings) : PageModel
    {
        [BindProperty]
        public ListingForm Form { get; set; } = new() { Condition = "Good" };

        public string? Error { get; private set; }

        public bool NoProfile { get; private set; }

        public IActionResult OnGet()
        {
            return new PageResult();
        }

        public async Task<IActionResult> OnPost()
        {
            Error = Form.MissingFieldMessage();
            if (Error is not null)
            {
                return new PageResult();
            }

            // The seller is the signed-in caller; the body never carries a seller id.
            var result = await listings.Create(Form.ToCreate());
            if (result.IsSuccess && result.Value is not null)
            {
                return new RedirectToPageResult("/Listings/Detail", new { id = result.Value.Id });
            }

            if (result.IsNotFound)
            {
                // The API answers 404 when the caller has no profile yet (or the category is gone).
                NoProfile = true;
                Error = result.Error;
                return new PageResult();
            }

            Error = result.IsForbidden
                ? "Your account is not allowed to post listings."
                : result.Error ?? "We could not create the listing. Please try again.";
            return new PageResult();
        }
    }
}
