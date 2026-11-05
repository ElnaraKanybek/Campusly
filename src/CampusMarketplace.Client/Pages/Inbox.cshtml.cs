using CampusMarketplace.Client.Api;
using CampusMarketplace.Client.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CampusMarketplace.Client.Pages
{
    public sealed record InboxRow(ConversationItem Conversation, string Title, bool IAmBuyer);

    [Authorize]
    public class InboxModel(IConversationsApi conversations, IListingsApi listings) : PageModel
    {
        public const string UntitledListing = "Listing no longer available";

        public IReadOnlyList<InboxRow> Rows { get; private set; } = [];

        public bool NoAccess { get; private set; }

        public bool Unavailable { get; private set; }

        public int TotalUnread => Rows.Sum(r => r.Conversation.UnreadCount);

        public async Task<IActionResult> OnGetAsync()
        {
            var result = await conversations.GetAll();
            if (result.IsForbidden)
            {
                NoAccess = true;
                return new PageResult { StatusCode = StatusCodes.Status403Forbidden };
            }

            if (!result.IsSuccess)
            {
                Unavailable = true;
                return new PageResult();
            }

            // Newest activity first, whatever order the API returned them in.
            var items = (result.Value ?? []).OrderByDescending(c => c.LastMessageAt).ToList();
            var me = CurrentUserId();
            var titles = await LoadTitles(items.Select(c => c.ListingId).Distinct().ToList());
            Rows = items
                .Select(c => new InboxRow(c, titles.GetValueOrDefault(c.ListingId, UntitledListing), me is not null && c.BuyerId == me))
                .ToList();
            return new PageResult();
        }

        // A listing that was removed or cannot be loaded must not hide the conversation about it.
        private async Task<Dictionary<Guid, string>> LoadTitles(List<Guid> listingIds)
        {
            var lookups = await Task.WhenAll(listingIds.Select(async id => (id, result: await listings.Get(id))));
            return lookups
                .Where(l => l.result.IsSuccess && l.result.Value is not null)
                .ToDictionary(l => l.id, l => l.result.Value!.Title);
        }

        private Guid? CurrentUserId()
        {
            return Guid.TryParse(User?.FindFirst("sub")?.Value, out var id) ? id : null;
        }
    }
}
