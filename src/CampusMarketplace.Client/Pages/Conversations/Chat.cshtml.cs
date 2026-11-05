using CampusMarketplace.Client.Api;
using CampusMarketplace.Client.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CampusMarketplace.Client.Pages.Conversations
{
    public sealed record ChatLine(MessageItem Message, bool Mine);

    [Authorize]
    public class ChatModel(IConversationsApi conversations) : PageModel
    {
        public const int PageSize = 50;
        public const int MaxLength = 2000;

        // Safety net for the "find the newest page" walk; 40 pages is 2000 messages.
        public const int MaxPagesToScan = 40;

        [BindProperty(SupportsGet = true)]
        public Guid Id { get; set; }

        [BindProperty(SupportsGet = true, Name = "page")]
        public int? PageNumber { get; set; }

        [BindProperty]
        public string? Body { get; set; }

        public ConversationItem? Conversation { get; private set; }

        public IReadOnlyList<ChatLine> Lines { get; private set; } = [];

        public int CurrentPage { get; private set; } = 1;

        public bool HasPrevious => CurrentPage > 1;

        public bool HasNext { get; private set; }

        public string? Error { get; private set; }

        public bool NoAccess { get; private set; }

        public bool Missing { get; private set; }

        public bool Unavailable { get; private set; }

        public Task<IActionResult> OnGetAsync()
        {
            return Load(markRead: true);
        }

        public async Task<IActionResult> OnPostSendAsync()
        {
            // The same 1-2000 rule the API applies; the API's own message is still shown if it rejects a message.
            var text = Body?.Trim() ?? string.Empty;
            if (text.Length == 0 || text.Length > MaxLength)
            {
                Error = $"Body must be between 1 and {MaxLength} characters.";
                return await Load(markRead: false);
            }

            var sent = await conversations.Send(Id, text);
            if (sent.IsSuccess)
            {
                return new RedirectToPageResult("/Conversations/Chat", new { id = Id });
            }

            if (sent.IsForbidden)
            {
                NoAccess = true;
                return new PageResult { StatusCode = StatusCodes.Status403Forbidden };
            }

            if (sent.IsNotFound)
            {
                Missing = true;
                return new PageResult { StatusCode = StatusCodes.Status404NotFound };
            }

            var result = await Load(markRead: false);
            Error = sent.IsUnavailable
                ? "Your message could not be sent right now. Please try again."
                : sent.Error ?? "Your message could not be sent.";
            return result;
        }

        private async Task<IActionResult> Load(bool markRead)
        {
            var conversation = await conversations.Get(Id);
            if (conversation.IsForbidden)
            {
                NoAccess = true;
                return new PageResult { StatusCode = StatusCodes.Status403Forbidden };
            }

            if (conversation.IsNotFound)
            {
                Missing = true;
                return new PageResult { StatusCode = StatusCodes.Status404NotFound };
            }

            if (!conversation.IsSuccess)
            {
                Unavailable = true;
                return new PageResult { StatusCode = StatusCodes.Status503ServiceUnavailable };
            }

            Conversation = conversation.Value;
            if (!await LoadMessages())
            {
                Unavailable = true;
                return new PageResult { StatusCode = StatusCodes.Status503ServiceUnavailable };
            }

            // Opening the chat marks the other person's messages read; a failure must not hide the messages.
            if (markRead)
            {
                await conversations.MarkRead(Id);
            }

            return new PageResult();
        }

        private async Task<bool> LoadMessages()
        {
            var requested = PageNumber is { } p ? Math.Max(p, 1) : (int?)null;
            var first = await conversations.Messages(Id, requested ?? 1, PageSize);
            if (!first.IsSuccess)
            {
                return false;
            }

            var page = requested ?? 1;
            var current = first.Value ?? [];

            // Without a page in the URL the chat opens on the newest page; messages arrive oldest first.
            if (requested is null)
            {
                for (var scanned = 0; scanned < MaxPagesToScan && current.Count == PageSize; scanned++)
                {
                    var next = await conversations.Messages(Id, page + 1, PageSize);
                    if (!next.IsSuccess)
                    {
                        return false;
                    }

                    if ((next.Value ?? []).Count == 0)
                    {
                        break;
                    }

                    page++;
                    current = next.Value!;
                }
            }
            else if (current.Count == PageSize)
            {
                var peek = await conversations.Messages(Id, page + 1, PageSize);
                HasNext = peek.IsSuccess && (peek.Value ?? []).Count > 0;
            }

            CurrentPage = page;
            var me = CurrentUserId();
            Lines = current.Select(m => new ChatLine(m, me is not null && m.SenderId == me)).ToList();
            return true;
        }

        private Guid? CurrentUserId()
        {
            return Guid.TryParse(User?.FindFirst("sub")?.Value, out var id) ? id : null;
        }
    }
}
