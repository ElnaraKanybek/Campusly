using CampusMarketplace.Client.Api;
using CampusMarketplace.Client.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CampusMarketplace.Client.Pages
{
    [Authorize]
    public class MyListingsModel(IUsersApi users, IListingsApi listings, IAvailabilityApi availability) : PageModel
    {
        public IReadOnlyList<MyListingRow> Rows { get; private set; } = [];

        public string? Error { get; private set; }

        [TempData]
        public string? Notice { get; set; }

        [TempData]
        public string? NoticeKind { get; set; }

        public async Task<IActionResult> OnGet()
        {
            // The seller id is the caller's own profile id, never taken from the request.
            var me = await users.GetMe();
            if (me.IsNotFound)
            {
                return new RedirectToPageResult("/Profile/Create");
            }

            if (!me.IsSuccess || me.Value is null)
            {
                Error = me.IsForbidden ? "You do not have access to your listings with this account." : "We could not load your profile. Please try again.";
                return new PageResult();
            }

            var mine = await listings.GetBySeller(me.Value.Id);
            if (!mine.IsSuccess)
            {
                Error = "We could not load your listings. Please try again.";
                return new PageResult();
            }

            var items = mine.Value ?? [];
            var sold = await SoldIds(items);
            Rows = items.OrderByDescending(l => l.CreatedAt).Select(l => new MyListingRow(l, sold.Contains(l.Id))).ToList();
            return new PageResult();
        }

        public async Task<IActionResult> OnPostDelete(Guid id)
        {
            var result = await listings.Delete(id);
            if (result.IsSuccess)
            {
                return Done("Listing deleted.", "notice");
            }

            if (result.IsForbidden)
            {
                return Done("That is not your listing, so you cannot delete it.", "error");
            }

            if (result.IsNotFound)
            {
                return Done("That listing no longer exists.", "error");
            }

            return Done(result.Error ?? "We could not delete the listing. Please try again.", "error");
        }

        private IActionResult Done(string message, string kind)
        {
            Notice = message;
            NoticeKind = kind;
            return new RedirectToPageResult("/MyListings");
        }

        private async Task<HashSet<Guid>> SoldIds(IReadOnlyList<ListingItem> items)
        {
            if (items.Count == 0)
            {
                return [];
            }

            // If availability cannot be read the list still shows; the API rejects edits to sold items anyway.
            var result = await availability.GetBatch(items.Select(l => l.Id));
            return result.IsSuccess && result.Value is { } statuses
                ? statuses.Where(s => s.Status == "Sold").Select(s => s.ListingId).ToHashSet()
                : [];
        }
    }

    public sealed record MyListingRow(ListingItem Listing, bool Sold);
}
