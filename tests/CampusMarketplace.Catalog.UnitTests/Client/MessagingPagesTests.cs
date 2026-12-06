using System.Net;
using System.Security.Claims;
using CampusMarketplace.Client.Api;
using CampusMarketplace.Client.Models;
using CampusMarketplace.Client.Pages;
using CampusMarketplace.Client.Pages.Conversations;
using CampusMarketplace.Client.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using NSubstitute;

namespace CampusMarketplace.Catalog.UnitTests.Client
{
    public class MessagingPagesTests
    {
        private static readonly Guid Me = Guid.NewGuid();
        private static readonly Guid Other = Guid.NewGuid();
        private static readonly Guid ConversationId = Guid.NewGuid();
        private static readonly Guid ListingId = Guid.NewGuid();
        private static readonly DateTime Start = new(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc);

        private readonly IConversationsApi conversations = Substitute.For<IConversationsApi>();
        private readonly IListingsApi listings = Substitute.For<IListingsApi>();

        private static ApiResult<T> Result<T>(HttpStatusCode status, T? value = default, string? error = null)
        {
            return new ApiResult<T>(status, value, error);
        }

        private static ConversationItem Conversation(Guid? id = null, Guid? listingId = null, DateTime? last = null, int unread = 0, Guid? buyer = null)
        {
            return new ConversationItem(id ?? ConversationId, listingId ?? ListingId, buyer ?? Me, Other, Start, last ?? Start, unread);
        }

        private static List<MessageItem> Messages(int count, Guid? sender = null, int firstMinute = 0)
        {
            return Enumerable.Range(0, count)
                .Select(i => new MessageItem(Guid.NewGuid(), ConversationId, sender ?? Me, $"m{firstMinute + i}", Start.AddMinutes(firstMinute + i), null))
                .ToList();
        }

        private static T SignedIn<T>(T page) where T : PageModel
        {
            var identity = new ClaimsIdentity([new Claim("sub", Me.ToString())], "test");
            page.PageContext = new PageContext { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) } };
            return page;
        }

        // ----- Inbox -----

        [Fact]
        public async Task Inbox_Conversations_AreListedNewestFirstWithUnreadCounts()
        {
            var older = Conversation(Guid.NewGuid(), Guid.NewGuid(), Start, unread: 0);
            var newer = Conversation(Guid.NewGuid(), Guid.NewGuid(), Start.AddHours(2), unread: 3);
            conversations.GetAll().Returns(Result(HttpStatusCode.OK, new List<ConversationItem> { older, newer }));
            listings.Get(Arg.Any<Guid>()).Returns(c => Result(HttpStatusCode.OK, new ListingItem(c.Arg<Guid>(), "Calculator", "d", 1m, "Good", 1, Other, "Downtown", Start, Start)));
            var page = SignedIn(new InboxModel(conversations, listings));

            var result = await page.OnGetAsync();

            Assert.IsType<PageResult>(result);
            Assert.Equal([newer.Id, older.Id], page.Rows.Select(r => r.Conversation.Id).ToArray());
            Assert.Equal(3, page.Rows[0].Conversation.UnreadCount);
            Assert.Equal(3, page.TotalUnread);
        }

        [Fact]
        public async Task Inbox_ShowsTheListingTitleAndWhetherTheCallerIsBuying()
        {
            var buying = Conversation(Guid.NewGuid(), buyer: Me);
            var selling = new ConversationItem(Guid.NewGuid(), Guid.NewGuid(), Other, Me, Start, Start.AddMinutes(1), 0);
            conversations.GetAll().Returns(Result(HttpStatusCode.OK, new List<ConversationItem> { buying, selling }));
            listings.Get(Arg.Any<Guid>()).Returns(c => Result(HttpStatusCode.OK, new ListingItem(c.Arg<Guid>(), "Desk lamp", "d", 1m, "Good", 1, Other, "Downtown", Start, Start)));
            var page = SignedIn(new InboxModel(conversations, listings));

            await page.OnGetAsync();

            Assert.All(page.Rows, r => Assert.Equal("Desk lamp", r.Title));
            Assert.False(page.Rows.Single(r => r.Conversation.Id == selling.Id).IAmBuyer);
            Assert.True(page.Rows.Single(r => r.Conversation.Id == buying.Id).IAmBuyer);
        }

        [Fact]
        public async Task Inbox_ListingThatCannotBeLoaded_StillShowsTheConversation()
        {
            conversations.GetAll().Returns(Result(HttpStatusCode.OK, new List<ConversationItem> { Conversation() }));
            listings.Get(Arg.Any<Guid>()).Returns(Result<ListingItem>(HttpStatusCode.NotFound));

            var page = SignedIn(new InboxModel(conversations, listings));
            await page.OnGetAsync();

            Assert.Equal(InboxModel.UntitledListing, Assert.Single(page.Rows).Title);
        }

        [Fact]
        public async Task Inbox_NoConversations_ShowsAnEmptyList()
        {
            conversations.GetAll().Returns(Result(HttpStatusCode.OK, new List<ConversationItem>()));

            var page = SignedIn(new InboxModel(conversations, listings));
            await page.OnGetAsync();

            Assert.Empty(page.Rows);
            Assert.False(page.Unavailable);
        }

        [Fact]
        public async Task Inbox_Forbidden_Returns403NoAccess()
        {
            conversations.GetAll().Returns(Result<List<ConversationItem>>(HttpStatusCode.Forbidden));
            var page = SignedIn(new InboxModel(conversations, listings));

            var result = await page.OnGetAsync();

            Assert.Equal(StatusCodes.Status403Forbidden, Assert.IsType<PageResult>(result).StatusCode);
            Assert.True(page.NoAccess);
        }

        [Fact]
        public async Task Inbox_ApiDown_ShowsUnavailableInsteadOfFailing()
        {
            conversations.GetAll().Returns(Result<List<ConversationItem>>(HttpStatusCode.ServiceUnavailable));
            var page = SignedIn(new InboxModel(conversations, listings));

            await page.OnGetAsync();

            Assert.True(page.Unavailable);
        }

        // ----- Chat: opening -----

        private ChatModel Chat(string? body = null, int? pageNumber = null)
        {
            conversations.Get(ConversationId).Returns(Result(HttpStatusCode.OK, Conversation()));
            conversations.MarkRead(ConversationId).Returns(Result<object>(HttpStatusCode.NoContent));
            return SignedIn(new ChatModel(conversations) { Id = ConversationId, Body = body, PageNumber = pageNumber });
        }

        [Fact]
        public async Task ChatOpen_ShortConversation_ShowsEverythingAndMarksItRead()
        {
            var page = Chat();
            conversations.Messages(ConversationId, 1, ChatModel.PageSize).Returns(Result(HttpStatusCode.OK, Messages(3)));

            var result = await page.OnGetAsync();

            Assert.IsType<PageResult>(result);
            Assert.Equal(3, page.Lines.Count);
            Assert.Equal(1, page.CurrentPage);
            await conversations.Received(1).MarkRead(ConversationId);
        }

        [Fact]
        public async Task ChatOpen_ManyMessages_OpensOnTheNewestPage()
        {
            var page = Chat();
            conversations.Messages(ConversationId, 1, ChatModel.PageSize).Returns(Result(HttpStatusCode.OK, Messages(ChatModel.PageSize)));
            conversations.Messages(ConversationId, 2, ChatModel.PageSize).Returns(Result(HttpStatusCode.OK, Messages(ChatModel.PageSize, firstMinute: 50)));
            conversations.Messages(ConversationId, 3, ChatModel.PageSize).Returns(Result(HttpStatusCode.OK, Messages(4, firstMinute: 100)));

            await page.OnGetAsync();

            Assert.Equal(3, page.CurrentPage);
            Assert.Equal(4, page.Lines.Count);
            Assert.True(page.HasPrevious);
            Assert.False(page.HasNext);
        }

        [Fact]
        public async Task ChatOpen_LastPageExactlyFull_StopsWhenTheNextPageIsEmpty()
        {
            var page = Chat();
            conversations.Messages(ConversationId, 1, ChatModel.PageSize).Returns(Result(HttpStatusCode.OK, Messages(ChatModel.PageSize)));
            conversations.Messages(ConversationId, 2, ChatModel.PageSize).Returns(Result(HttpStatusCode.OK, new List<MessageItem>()));

            await page.OnGetAsync();

            Assert.Equal(1, page.CurrentPage);
            Assert.Equal(ChatModel.PageSize, page.Lines.Count);
        }

        [Fact]
        public async Task ChatOpen_ExplicitPage_LoadsThatPageAndOffersNeighbours()
        {
            var page = Chat(pageNumber: 2);
            conversations.Messages(ConversationId, 2, ChatModel.PageSize).Returns(Result(HttpStatusCode.OK, Messages(ChatModel.PageSize, firstMinute: 50)));
            conversations.Messages(ConversationId, 3, ChatModel.PageSize).Returns(Result(HttpStatusCode.OK, Messages(1, firstMinute: 100)));

            await page.OnGetAsync();

            Assert.Equal(2, page.CurrentPage);
            Assert.True(page.HasPrevious);
            Assert.True(page.HasNext);
            await conversations.DidNotReceive().Messages(ConversationId, 1, Arg.Any<int>());
        }

        [Fact]
        public async Task ChatOpen_PageSizeNeverExceeds100()
        {
            Assert.InRange(ChatModel.PageSize, 1, 100);
            var page = Chat();
            conversations.Messages(ConversationId, 1, Arg.Any<int>()).Returns(Result(HttpStatusCode.OK, Messages(1)));

            await page.OnGetAsync();

            await conversations.Received().Messages(ConversationId, 1, ChatModel.PageSize);
        }

        [Fact]
        public async Task ChatOpen_MarksMyMessagesAsMineBySubClaim()
        {
            var page = Chat();
            var mixed = new List<MessageItem>
            {
                new(Guid.NewGuid(), ConversationId, Me, "mine", Start, null),
                new(Guid.NewGuid(), ConversationId, Other, "theirs", Start.AddMinutes(1), null)
            };
            conversations.Messages(ConversationId, 1, ChatModel.PageSize).Returns(Result(HttpStatusCode.OK, mixed));

            await page.OnGetAsync();

            Assert.True(page.Lines[0].Mine);
            Assert.False(page.Lines[1].Mine);
        }

        [Fact]
        public async Task ChatOpen_Forbidden_ShowsNoAccessAndNeverLoadsMessages()
        {
            conversations.Get(ConversationId).Returns(Result<ConversationItem>(HttpStatusCode.Forbidden));
            var page = SignedIn(new ChatModel(conversations) { Id = ConversationId });

            var result = await page.OnGetAsync();

            Assert.Equal(StatusCodes.Status403Forbidden, Assert.IsType<PageResult>(result).StatusCode);
            Assert.True(page.NoAccess);
            await conversations.DidNotReceive().Messages(Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<int>());
            await conversations.DidNotReceive().MarkRead(Arg.Any<Guid>());
        }

        [Fact]
        public async Task ChatOpen_UnknownConversation_ShowsNotFound()
        {
            conversations.Get(ConversationId).Returns(Result<ConversationItem>(HttpStatusCode.NotFound));
            var page = SignedIn(new ChatModel(conversations) { Id = ConversationId });

            var result = await page.OnGetAsync();

            Assert.Equal(StatusCodes.Status404NotFound, Assert.IsType<PageResult>(result).StatusCode);
            Assert.True(page.Missing);
        }

        [Fact]
        public async Task ChatOpen_ApiDown_ShowsUnavailableWith503()
        {
            conversations.Get(ConversationId).Returns(Result<ConversationItem>(HttpStatusCode.ServiceUnavailable));
            var page = SignedIn(new ChatModel(conversations) { Id = ConversationId });

            var result = await page.OnGetAsync();

            Assert.Equal(StatusCodes.Status503ServiceUnavailable, Assert.IsType<PageResult>(result).StatusCode);
            Assert.True(page.Unavailable);
        }

        [Fact]
        public async Task ChatOpen_MarkReadFails_StillShowsTheMessages()
        {
            var page = Chat();
            conversations.Messages(ConversationId, 1, ChatModel.PageSize).Returns(Result(HttpStatusCode.OK, Messages(2)));
            conversations.MarkRead(ConversationId).Returns(Result<object>(HttpStatusCode.ServiceUnavailable));

            var result = await page.OnGetAsync();

            Assert.IsType<PageResult>(result);
            Assert.Equal(2, page.Lines.Count);
            Assert.False(page.Unavailable);
        }

        // ----- Chat: sending -----

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public async Task ChatSend_EmptyBody_ShowsTheRuleWithoutCallingTheApi(string? body)
        {
            var page = Chat(body);
            conversations.Messages(ConversationId, 1, ChatModel.PageSize).Returns(Result(HttpStatusCode.OK, Messages(1)));

            await page.OnPostSendAsync();

            Assert.Equal("Body must be between 1 and 2000 characters.", page.Error);
            await conversations.DidNotReceive().Send(Arg.Any<Guid>(), Arg.Any<string>());
        }

        [Fact]
        public async Task ChatSend_Body2001Characters_IsRejectedLocally()
        {
            var page = Chat(new string('a', 2001));
            conversations.Messages(ConversationId, 1, ChatModel.PageSize).Returns(Result(HttpStatusCode.OK, Messages(1)));

            await page.OnPostSendAsync();

            Assert.NotNull(page.Error);
            await conversations.DidNotReceive().Send(Arg.Any<Guid>(), Arg.Any<string>());
        }

        [Fact]
        public async Task ChatSend_Body2000Characters_IsSentAndRedirectsToTheNewestMessages()
        {
            var text = new string('a', 2000);
            var page = Chat(text);
            conversations.Send(ConversationId, text).Returns(Result(HttpStatusCode.Created, new MessageItem(Guid.NewGuid(), ConversationId, Me, text, Start, null)));

            var result = await page.OnPostSendAsync();

            var redirect = Assert.IsType<RedirectToPageResult>(result);
            Assert.Equal("/Conversations/Chat", redirect.PageName);
            Assert.Equal(ConversationId, redirect.RouteValues!["id"]);
        }

        [Fact]
        public async Task ChatSend_PaddedBody_IsTrimmedAndSendsNoSenderId()
        {
            var page = Chat("  hello  ");
            conversations.Send(ConversationId, "hello").Returns(Result(HttpStatusCode.Created, new MessageItem(Guid.NewGuid(), ConversationId, Me, "hello", Start, null)));

            await page.OnPostSendAsync();

            // The module only takes the conversation id and the text: the API reads the sender from the token.
            await conversations.Received(1).Send(ConversationId, "hello");
        }

        [Fact]
        public async Task ChatSend_ApiRejectsTheMessage_ShowsItsMessageAndKeepsTheDraft()
        {
            var page = Chat("rejected text");
            conversations.Send(ConversationId, "rejected text").Returns(Result<MessageItem>(HttpStatusCode.BadRequest, error: "Body must be between 1 and 2000 characters."));
            conversations.Messages(ConversationId, 1, ChatModel.PageSize).Returns(Result(HttpStatusCode.OK, Messages(1)));

            var result = await page.OnPostSendAsync();

            Assert.IsType<PageResult>(result);
            Assert.Equal("Body must be between 1 and 2000 characters.", page.Error);
            Assert.Equal("rejected text", page.Body);
        }

        [Fact]
        public async Task ChatSend_Forbidden_ShowsNoAccess()
        {
            var page = Chat("hi");
            conversations.Send(ConversationId, "hi").Returns(Result<MessageItem>(HttpStatusCode.Forbidden));

            var result = await page.OnPostSendAsync();

            Assert.Equal(StatusCodes.Status403Forbidden, Assert.IsType<PageResult>(result).StatusCode);
            Assert.True(page.NoAccess);
        }

        [Fact]
        public async Task ChatSend_ConversationGone_ShowsNotFound()
        {
            var page = Chat("hi");
            conversations.Send(ConversationId, "hi").Returns(Result<MessageItem>(HttpStatusCode.NotFound));

            var result = await page.OnPostSendAsync();

            Assert.Equal(StatusCodes.Status404NotFound, Assert.IsType<PageResult>(result).StatusCode);
            Assert.True(page.Missing);
        }

        [Fact]
        public async Task ChatSend_ApiDown_ShowsAFriendlyErrorAndKeepsTheDraft()
        {
            var page = Chat("hi");
            conversations.Send(ConversationId, "hi").Returns(Result<MessageItem>(HttpStatusCode.ServiceUnavailable, error: ApiClient.UnavailableMessage));
            conversations.Messages(ConversationId, 1, ChatModel.PageSize).Returns(Result(HttpStatusCode.OK, Messages(1)));

            await page.OnPostSendAsync();

            Assert.Contains("could not be sent", page.Error);
            Assert.Equal("hi", page.Body);
        }

        // ----- Message seller -----

        private StartModel StartPage()
        {
            return SignedIn(new StartModel(conversations));
        }

        [Fact]
        public async Task Start_NewConversation_OpensIt()
        {
            conversations.Start(ListingId, null).Returns(Result(HttpStatusCode.Created, Conversation()));

            var result = await StartPage().OnPostAsync(ListingId);

            var redirect = Assert.IsType<RedirectToPageResult>(result);
            Assert.Equal("/Conversations/Chat", redirect.PageName);
            Assert.Equal(ConversationId, redirect.RouteValues!["id"]);
        }

        [Fact]
        public async Task Start_ReusedConversation_OpensTheExistingOne()
        {
            conversations.Start(ListingId, null).Returns(Result(HttpStatusCode.OK, Conversation()));

            var result = await StartPage().OnPostAsync(ListingId);

            Assert.Equal("/Conversations/Chat", Assert.IsType<RedirectToPageResult>(result).PageName);
        }

        [Fact]
        public async Task Start_ConflictThenSuccess_RetriesOnceAndOpensIt()
        {
            conversations.Start(ListingId, null).Returns(
                Result<ConversationItem>(HttpStatusCode.Conflict, error: "A conversation for this listing and buyer was just created. Please retry."),
                Result(HttpStatusCode.OK, Conversation()));

            var result = await StartPage().OnPostAsync(ListingId);

            Assert.IsType<RedirectToPageResult>(result);
            await conversations.Received(2).Start(ListingId, null);
            await conversations.DidNotReceive().GetAll();
        }

        [Fact]
        public async Task Start_ConflictTwice_OpensTheExistingConversationFromTheInbox()
        {
            conversations.Start(ListingId, null).Returns(Result<ConversationItem>(HttpStatusCode.Conflict, error: "retry"));
            var existing = Conversation(Guid.NewGuid());
            conversations.GetAll().Returns(Result(HttpStatusCode.OK, new List<ConversationItem> { Conversation(Guid.NewGuid(), Guid.NewGuid()), existing }));

            var result = await StartPage().OnPostAsync(ListingId);

            var redirect = Assert.IsType<RedirectToPageResult>(result);
            Assert.Equal(existing.Id, redirect.RouteValues!["id"]);
            await conversations.Received(2).Start(ListingId, null);
        }

        [Fact]
        public async Task Start_ConflictTwiceAndNothingToOpen_ShowsAnError()
        {
            conversations.Start(ListingId, null).Returns(Result<ConversationItem>(HttpStatusCode.Conflict, error: "retry"));
            conversations.GetAll().Returns(Result(HttpStatusCode.OK, new List<ConversationItem>()));
            var page = StartPage();

            var result = await page.OnPostAsync(ListingId);

            Assert.Equal(StatusCodes.Status409Conflict, Assert.IsType<PageResult>(result).StatusCode);
            Assert.False(string.IsNullOrEmpty(page.Error));
        }

        [Fact]
        public async Task Start_SellerOnOwnListing_ShowsTheApiMessage()
        {
            conversations.Start(ListingId, null).Returns(Result<ConversationItem>(HttpStatusCode.BadRequest, error: "Sellers cannot start a conversation about their own listing."));
            var page = StartPage();

            var result = await page.OnPostAsync(ListingId);

            Assert.Equal(StatusCodes.Status400BadRequest, Assert.IsType<PageResult>(result).StatusCode);
            Assert.Equal("Sellers cannot start a conversation about their own listing.", page.Error);
        }

        [Fact]
        public async Task Start_NoProfileOrUnknownListing_ShowsTheApiMessage()
        {
            conversations.Start(ListingId, null).Returns(Result<ConversationItem>(HttpStatusCode.NotFound, error: "Buyer does not exist."));
            var page = StartPage();

            var result = await page.OnPostAsync(ListingId);

            Assert.Equal(StatusCodes.Status404NotFound, Assert.IsType<PageResult>(result).StatusCode);
            Assert.Equal("Buyer does not exist.", page.Error);
        }

        [Fact]
        public async Task Start_Forbidden_ShowsNoAccess()
        {
            conversations.Start(ListingId, null).Returns(Result<ConversationItem>(HttpStatusCode.Forbidden));
            var page = StartPage();

            var result = await page.OnPostAsync(ListingId);

            Assert.Equal(StatusCodes.Status403Forbidden, Assert.IsType<PageResult>(result).StatusCode);
            Assert.True(page.NoAccess);
        }

        [Fact]
        public async Task Start_ApiDown_ShowsAFriendlyMessage()
        {
            conversations.Start(ListingId, null).Returns(Result<ConversationItem>(HttpStatusCode.ServiceUnavailable, error: ApiClient.UnavailableMessage));
            var page = StartPage();

            await page.OnPostAsync(ListingId);

            Assert.Contains("unavailable", page.Error);
        }

        [Fact]
        public void Start_Get_RedirectsAwayBecauseTheButtonPostsToIt()
        {
            var result = StartPage().OnGet();

            Assert.Equal("/Search", Assert.IsType<RedirectToPageResult>(result).PageName);
        }
    }
}
