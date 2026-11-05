using CampusMarketplace.Client.Api;
using CampusMarketplace.Client.Models;
using CampusMarketplace.Client.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CampusMarketplace.Client.Pages.Listings
{
    public class DetailModel(
        IListingsApi listings,
        IUsersApi users,
        IMediaApi media,
        ApiLocation location,
        InventoryClient inventory,
        ApiClient api,
        TimeProvider clock) : PageModel
    {
        [BindProperty(SupportsGet = true)]
        public Guid Id { get; set; }

        public ListingItem? Listing { get; private set; }

        public UserSummary? Seller { get; private set; }

        public IReadOnlyList<Photo> Photos { get; private set; } = [];

        [BindProperty]
        public int HoldHours { get; set; } = 24;

        public AvailabilityView? Availability { get; private set; }

        public IReadOnlyList<AvailabilityHistoryEntry> History { get; private set; } = [];

        public AvailabilityActions Actions { get; private set; } = AvailabilityActions.None;

        public Guid? CurrentUserId { get; private set; }

        public DateTime Now => clock.GetUtcNow().UtcDateTime;

        [TempData]
        public string? Notice { get; set; }

        [TempData]
        public string? NoticeKind { get; set; }

        public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
        {
            ApiResult<ListingItem> listingResult;
            try
            {
                listingResult = await listings.Get(Id);
            }
            catch (HttpRequestException)
            {
                Notice = "This listing could not be loaded right now. Please try again shortly.";
                NoticeKind = "error";
                return new PageResult { StatusCode = StatusCodes.Status503ServiceUnavailable };
            }

            // ApiClient reports an unreachable API as a 503 result rather than throwing.
            if (listingResult.IsUnavailable)
            {
                Notice = "This listing could not be loaded right now. Please try again shortly.";
                NoticeKind = "error";
                return new PageResult { StatusCode = StatusCodes.Status503ServiceUnavailable };
            }

            if (!listingResult.IsSuccess || listingResult.Value is null)
            {
                return new NotFoundResult();
            }

            Listing = listingResult.Value;

            // A missing public seller summary should not hide the listing itself.
            var seller = await users.GetSummary(Listing.SellerId);
            Seller = seller.IsSuccess ? seller.Value : null;

            // Photos are public too; if they cannot be loaded the listing still shows without them.
            var photos = await media.GetByListing(Id);
            Photos = photos.IsSuccess && photos.Value is { } items
                ? items.OrderBy(p => p.DisplayOrder).Select(p => new Photo(location.Resolve(p.ContentUrl), p.OriginalFileName)).ToList()
                : [];

            try
            {
                await Load(cancellationToken);
            }
            catch (HttpRequestException)
            {
                Availability = null;
                History = [];
                Actions = AvailabilityActions.None;
                Notice = "Availability could not be loaded right now. Please try again shortly.";
                NoticeKind = "error";
            }

            return new PageResult();
        }

        public Task<IActionResult> OnPostReserveAsync(CancellationToken cancellationToken)
        {
            if (HoldHours < AvailabilityActions.MinHoldHours || HoldHours > AvailabilityActions.MaxHoldHours)
            {
                return Task.FromResult(Finish(InventoryOutcome.Invalid, "reserve"));
            }

            return Act(() => inventory.Reserve(Id, HoldHours, cancellationToken), "reserve");
        }

        public Task<IActionResult> OnPostReleaseAsync(CancellationToken cancellationToken)
        {
            return Act(() => inventory.Release(Id, cancellationToken), "release");
        }

        public Task<IActionResult> OnPostSellAsync(CancellationToken cancellationToken)
        {
            return Act(() => inventory.Sell(Id, cancellationToken), "sell");
        }

        private async Task<IActionResult> Act(Func<Task<InventoryOutcome>> call, string action)
        {
            if (User.Identity?.IsAuthenticated != true)
            {
                return Challenge(new AuthenticationProperties { RedirectUri = LocalUrl.Local(Request.Path) });
            }

            try
            {
                return Finish(await call(), action);
            }
            catch (HttpRequestException)
            {
                return Finish(InventoryOutcome.Failed, action);
            }
        }

        private IActionResult Finish(InventoryOutcome outcome, string action)
        {
            (Notice, NoticeKind) = outcome switch
            {
                InventoryOutcome.Done => (action switch
                {
                    "reserve" => "Reserved. It is on hold for you.",
                    "release" => "The hold has been released.",
                    _ => "Marked as sold."
                }, "ok"),
                InventoryOutcome.AlreadyReserved => (action == "reserve"
                    ? "Someone else just reserved it. The status below is up to date."
                    : "The status changed in the meantime. The status below is up to date.", "warn"),
                InventoryOutcome.NoAccess => ("You do not have access to do that.", "error"),
                InventoryOutcome.NotFound => ("This listing has no availability record.", "error"),
                InventoryOutcome.Invalid => ($"The hold must be between {AvailabilityActions.MinHoldHours} and {AvailabilityActions.MaxHoldHours} hours.", "error"),
                _ => ("Something went wrong. Please try again.", "error")
            };
            return RedirectToPage(new { id = Id });
        }

        private async Task Load(CancellationToken cancellationToken)
        {
            Availability = await inventory.Get(Id, cancellationToken);
            if (Availability is null)
            {
                return;
            }

            History = await inventory.History(Id, cancellationToken);
            if (User.Identity?.IsAuthenticated == true)
            {
                var me = await api.GetWithStatus<SignedInProfile>("api/users/me", cancellationToken);
                CurrentUserId = me.IsSuccess ? me.Value?.Id : null;
            }

            Actions = AvailabilityActions.For(Availability, CurrentUserId, Now);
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
