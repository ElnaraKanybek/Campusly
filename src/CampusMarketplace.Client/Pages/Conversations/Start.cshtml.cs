using CampusMarketplace.Client.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CampusMarketplace.Client.Pages.Conversations
{
    // Target of the "Message seller" button on listing detail. Only the listing id is posted: the API takes
    // the buyer from the access token, so there is no buyer, sender or user id to tamper with.
    [Authorize]
    public class StartModel(IConversationsApi conversations) : PageModel
    {
        public Guid ListingId { get; private set; }

        public string? Error { get; private set; }

        public bool NoAccess { get; private set; }

        public IActionResult OnGet()
        {
            return new RedirectToPageResult("/Search");
        }

        public async Task<IActionResult> OnPostAsync(Guid listingId)
        {
            ListingId = listingId;
            var result = await conversations.Start(listingId, null);

            // A 409 means another request just created the same conversation. Try once more, which now finds it.
            if (result.IsConflict)
            {
                result = await conversations.Start(listingId, null);
            }

            if (result.IsConflict)
            {
                var all = await conversations.GetAll();
                var existing = all.Value?.FirstOrDefault(c => c.ListingId == listingId);
                if (existing is not null)
                {
                    return Open(existing.Id);
                }
            }

            if (result.IsSuccess && result.Value is { } conversation)
            {
                return Open(conversation.Id);
            }

            NoAccess = result.IsForbidden;
            Error = result.IsForbidden
                ? null
                : result.IsUnavailable
                    ? "Messaging is unavailable right now. Please try again in a moment."
                    : result.Error ?? "The conversation could not be started.";
            return new PageResult { StatusCode = result.Status is >= 400 and < 600 ? result.Status : StatusCodes.Status500InternalServerError };
        }

        private static IActionResult Open(Guid conversationId)
        {
            return new RedirectToPageResult("/Conversations/Chat", new { id = conversationId });
        }
    }
}
