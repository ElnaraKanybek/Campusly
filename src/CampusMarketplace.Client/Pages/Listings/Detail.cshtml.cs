using CampusMarketplace.Client.Api;
using CampusMarketplace.Client.Models;
using CampusMarketplace.Client.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CampusMarketplace.Client.Pages.Listings
{
    public class DetailModel(IListingsApi listings, IUsersApi users, IMediaApi media, ApiLocation api) : PageModel
    {
        [BindProperty(SupportsGet = true)]
        public Guid Id { get; set; }

        public ListingItem? Listing { get; private set; }

        public UserSummary? Seller { get; private set; }

        public IReadOnlyList<Photo> Photos { get; private set; } = [];

        public async Task<IActionResult> OnGet()
        {
            var listing = await listings.Get(Id);
            if (!listing.IsSuccess)
            {
                return new NotFoundResult();
            }

            Listing = listing.Value;

            // The summary is public and only carries the id, name and campus; a missing one just hides the card.
            var seller = await users.GetSummary(Listing!.SellerId);
            Seller = seller.IsSuccess ? seller.Value : null;

            // Photos are public too; if they cannot be loaded the listing still shows without them.
            var photos = await media.GetByListing(Id);
            Photos = photos.IsSuccess && photos.Value is { } items
                ? items.OrderBy(p => p.DisplayOrder).Select(p => new Photo(api.Resolve(p.ContentUrl), p.OriginalFileName)).ToList()
                : [];
            return new PageResult();
        }

        public static string ConditionLabel(string condition)
        {
            foreach (var (value, label) in ListingForm.Conditions)
            {
                if (value == condition)
                {
                    return label;
                }
            }

            return condition;
        }
    }

    public sealed record Photo(string Url, string Name);
}
