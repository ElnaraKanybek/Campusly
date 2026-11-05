using CampusMarketplace.Client.Api;
using CampusMarketplace.Client.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CampusMarketplace.Client.Pages.Listings
{
    public class DetailModel(IListingsApi listings, IUsersApi users) : PageModel
    {
        [BindProperty(SupportsGet = true)]
        public Guid Id { get; set; }

        public ListingItem? Listing { get; private set; }

        public UserSummary? Seller { get; private set; }

        public bool Unavailable { get; private set; }

        public async Task<IActionResult> OnGet()
        {
            var listing = await listings.Get(Id);

            // The page is public, so an API outage shows a notice instead of an error.
            if (listing.IsUnavailable)
            {
                Unavailable = true;
                return new PageResult();
            }

            if (!listing.IsSuccess)
            {
                return new NotFoundResult();
            }

            Listing = listing.Value;

            // The summary is public and only carries the id, name and campus; a missing one just hides the card.
            var seller = await users.GetSummary(Listing!.SellerId);
            Seller = seller.IsSuccess ? seller.Value : null;
            return new PageResult();
        }
    }
}
