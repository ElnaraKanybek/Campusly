using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using CampusMarketplace.Client.Api;
using CampusMarketplace.Client.Models;
using CampusMarketplace.Client.Pages.Listings;
using CampusMarketplace.Client.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using NSubstitute;

namespace CampusMarketplace.Catalog.UnitTests.Client
{
    public class AvailabilityActionsTests
    {
        private static readonly DateTime Now = new(2026, 11, 4, 12, 0, 0, DateTimeKind.Utc);
        private static readonly Guid Seller = Guid.NewGuid();
        private static readonly Guid Buyer = Guid.NewGuid();
        private static readonly Guid Other = Guid.NewGuid();

        private static AvailabilityView Item(AvailabilityStatus status, Guid? holder = null, DateTime? until = null)
        {
            return new AvailabilityView(Guid.NewGuid(), status, Seller, holder, until, Now);
        }

        [Fact]
        public void SignedOut_AvailableItem_OffersOnlySignIn()
        {
            var actions = AvailabilityActions.For(Item(AvailabilityStatus.Available), null, Now);

            Assert.True(actions.SignInToReserve);
            Assert.False(actions.CanReserve || actions.CanSell || actions.CanRelease || actions.CanCancelHold);
        }

        [Fact]
        public void SignedOut_ReservedItem_OffersNothing()
        {
            Assert.Equal(AvailabilityActions.None, AvailabilityActions.For(Item(AvailabilityStatus.Reserved, Buyer, Now.AddHours(2)), null, Now));
        }

        [Fact]
        public void Buyer_AvailableItem_CanReserve()
        {
            var actions = AvailabilityActions.For(Item(AvailabilityStatus.Available), Buyer, Now);

            Assert.True(actions.CanReserve);
            Assert.False(actions.CanSell || actions.CanRelease || actions.CanCancelHold);
        }

        [Fact]
        public void Buyer_OwnHold_CanCancelOnly()
        {
            var actions = AvailabilityActions.For(Item(AvailabilityStatus.Reserved, Buyer, Now.AddHours(2)), Buyer, Now);

            Assert.True(actions.CanCancelHold);
            Assert.False(actions.CanReserve || actions.CanSell || actions.CanRelease);
        }

        [Fact]
        public void Buyer_SomeoneElsesHold_SeesNoActions()
        {
            Assert.Equal(AvailabilityActions.None, AvailabilityActions.For(Item(AvailabilityStatus.Reserved, Other, Now.AddHours(2)), Buyer, Now));
        }

        [Fact]
        public void Seller_ReservedItem_CanReleaseAndSellButNotReserve()
        {
            var actions = AvailabilityActions.For(Item(AvailabilityStatus.Reserved, Buyer, Now.AddHours(2)), Seller, Now);

            Assert.True(actions.CanRelease);
            Assert.True(actions.CanSell);
            Assert.False(actions.CanReserve || actions.CanCancelHold);
        }

        [Fact]
        public void Seller_AvailableItem_CanSellButNothingToRelease()
        {
            var actions = AvailabilityActions.For(Item(AvailabilityStatus.Available), Seller, Now);

            Assert.True(actions.CanSell);
            Assert.False(actions.CanRelease || actions.CanReserve);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void SoldItem_NobodySeesActions(bool signedInAsSeller)
        {
            Assert.Equal(AvailabilityActions.None, AvailabilityActions.For(Item(AvailabilityStatus.Sold, Buyer), signedInAsSeller ? Seller : Buyer, Now));
            Assert.Equal(AvailabilityActions.None, AvailabilityActions.For(Item(AvailabilityStatus.Sold, Buyer), null, Now));
        }

        [Fact]
        public void ExpiredHold_CountsAsAvailable()
        {
            var item = Item(AvailabilityStatus.Reserved, Other, Now.AddMinutes(-1));

            Assert.Equal(AvailabilityStatus.Available, AvailabilityActions.EffectiveStatus(item, Now));
            Assert.True(AvailabilityActions.For(item, Buyer, Now).CanReserve);
        }

        [Fact]
        public void LiveHold_StaysReserved()
        {
            Assert.Equal(AvailabilityStatus.Reserved, AvailabilityActions.EffectiveStatus(Item(AvailabilityStatus.Reserved, Other, Now.AddMinutes(1)), Now));
        }

        [Theory]
        [InlineData(HttpStatusCode.OK, InventoryOutcome.Done)]
        [InlineData(HttpStatusCode.Conflict, InventoryOutcome.AlreadyReserved)]
        [InlineData(HttpStatusCode.Forbidden, InventoryOutcome.NoAccess)]
        [InlineData(HttpStatusCode.NotFound, InventoryOutcome.NotFound)]
        [InlineData(HttpStatusCode.BadRequest, InventoryOutcome.Invalid)]
        [InlineData(HttpStatusCode.InternalServerError, InventoryOutcome.Failed)]
        public void Outcome_MapsFromStatus(HttpStatusCode status, InventoryOutcome expected)
        {
            Assert.Equal(expected, InventoryOutcomes.From(status));
        }

        [Theory]
        [InlineData(150, "2h 30m left")]
        [InlineData(45, "45m left")]
        [InlineData(0.5, "less than a minute left")]
        [InlineData(-5, "hold has ended")]
        public void Countdown_FormatsTimeLeft(double minutes, string expected)
        {
            Assert.Equal(expected, HoldCountdown.Format(Now.AddMinutes(minutes), Now));
        }
    }

    public class ListingDetailAvailabilityTests
    {
        private static readonly Guid ListingId = Guid.NewGuid();
        private static readonly Guid Me = Guid.NewGuid();
        private static readonly Guid Seller = Guid.NewGuid();

        private sealed class FixedClock : TimeProvider
        {
            public override DateTimeOffset GetUtcNow()
            {
                return new DateTimeOffset(2026, 11, 4, 12, 0, 0, TimeSpan.Zero);
            }
        }

        private sealed class Stub(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
        {
            public List<(HttpMethod Method, string Path, string Body, bool HasAuth)> Calls { get; } = [];

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
                Calls.Add((request.Method, request.RequestUri!.AbsolutePath, body, request.Headers.Authorization is not null));
                return respond(request);
            }
        }

        private static HttpResponseMessage Json(HttpStatusCode status, string json)
        {
            return new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }

        private static string ItemJson(string status, Guid? holder = null, DateTime? until = null)
        {
            return JsonSerializer.Serialize(new { listingId = ListingId, status, sellerId = Seller, reservedByUserId = holder, reservedUntil = until, updatedAt = DateTime.UtcNow });
        }

        private static IMediaApi NoPhotos()
        {
            var media = Substitute.For<IMediaApi>();
            media.GetByListing(Arg.Any<Guid>()).Returns(new ApiResult<List<MediaItem>>(HttpStatusCode.OK, [], null));
            return media;
        }

        private static (DetailModel Model, Stub Stub) Build(Func<HttpRequestMessage, HttpResponseMessage> respond, bool signedIn, Action<IListingsApi>? configureListings = null)
        {
            var tokens = Substitute.For<IAccessTokenProvider>();
            tokens.GetAccessToken().Returns(signedIn ? "token" : null);
            var stub = new Stub(respond);
            var api = new ApiClient(new HttpClient(new BearerTokenHandler(tokens) { InnerHandler = stub }) { BaseAddress = new Uri("http://api.test/") });
            var listing = new ListingItem(ListingId, "Item", "Description", 10m, "Good", 1, Seller, "Campus", DateTime.UtcNow, DateTime.UtcNow);
            var listings = Substitute.For<IListingsApi>();
            listings.Get(ListingId).Returns(new ApiResult<ListingItem>(HttpStatusCode.OK, listing, null));
            configureListings?.Invoke(listings);
            var users = Substitute.For<IUsersApi>();
            users.GetSummary(Seller).Returns(new ApiResult<UserSummary>(HttpStatusCode.OK, new UserSummary(Seller, "Seller", "Name", "Campus"), null));
            var model = new DetailModel(listings, users, NoPhotos(), new ApiLocation("http://api.test"), new InventoryClient(api), api, new FixedClock()) { Id = ListingId };
            var http = new DefaultHttpContext();
            if (signedIn)
            {
                http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "x")], "test"));
            }

            model.PageContext = new PageContext { HttpContext = http };
            model.TempData = new Microsoft.AspNetCore.Mvc.ViewFeatures.TempDataDictionary(http, Substitute.For<Microsoft.AspNetCore.Mvc.ViewFeatures.ITempDataProvider>());
            return (model, stub);
        }

        private static HttpResponseMessage Route(HttpRequestMessage request, HttpResponseMessage? action = null)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (path == "/api/users/me")
            {
                return Json(HttpStatusCode.OK, $$"""{"id":"{{Me}}"}""");
            }

            if (path.EndsWith("/history"))
            {
                return Json(HttpStatusCode.OK, """[{"fromStatus":"Available","toStatus":"Reserved","changedByUserId":null,"changedAt":"2026-11-04T10:00:00Z"}]""");
            }

            if (request.Method == HttpMethod.Post && action is not null)
            {
                return action;
            }

            return Json(HttpStatusCode.OK, ItemJson("Available"));
        }

        [Fact]
        public async Task Get_SignedOut_ShowsStatusAndHistoryWithoutAToken()
        {
            var (model, stub) = Build(request => Route(request), signedIn: false);

            await model.OnGetAsync(CancellationToken.None);

            Assert.Equal(AvailabilityStatus.Available, model.Availability!.Status);
            Assert.Single(model.History);
            Assert.True(model.Actions.SignInToReserve);
            Assert.DoesNotContain(stub.Calls, call => call.HasAuth || call.Path == "/api/users/me");
        }

        [Fact]
        public async Task Get_UnknownListing_ShowsNothing()
        {
            var (model, _) = Build(_ => new HttpResponseMessage(HttpStatusCode.NotFound), signedIn: false);

            await model.OnGetAsync(CancellationToken.None);

            Assert.Null(model.Availability);
            Assert.Equal(AvailabilityActions.None, model.Actions);
        }

        [Fact]
        public async Task Get_SignedInBuyer_CanReserve()
        {
            var (model, _) = Build(request => Route(request), signedIn: true);

            await model.OnGetAsync(CancellationToken.None);

            Assert.Equal(Me, model.CurrentUserId);
            Assert.True(model.Actions.CanReserve);
        }

        [Fact]
        public async Task Reserve_SendsOnlyTheHoldHours_NeverAUserId()
        {
            var (model, stub) = Build(request => Route(request, Json(HttpStatusCode.OK, ItemJson("Reserved", Me, DateTime.UtcNow.AddHours(5)))), signedIn: true);
            model.HoldHours = 5;

            var result = await model.OnPostReserveAsync(CancellationToken.None);

            var post = Assert.Single(stub.Calls, call => call.Method == HttpMethod.Post);
            Assert.Equal($"/api/inventory/{ListingId}/reserve", post.Path);
            Assert.Equal("""{"holdHours":5}""", post.Body);
            Assert.True(post.HasAuth);
            Assert.IsType<RedirectToPageResult>(result);
            Assert.Equal("ok", model.NoticeKind);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(73)]
        [InlineData(-1)]
        public async Task Reserve_HoldOutsideOneToSeventyTwo_IsRefusedWithoutCallingTheApi(int hours)
        {
            var (model, stub) = Build(request => Route(request), signedIn: true);
            model.HoldHours = hours;

            await model.OnPostReserveAsync(CancellationToken.None);

            Assert.Empty(stub.Calls);
            Assert.Equal("error", model.NoticeKind);
            Assert.Contains("between 1 and 72", model.Notice);
        }

        [Fact]
        public async Task Reserve_Conflict_SaysSomeoneElseReservedAndRefreshes()
        {
            var (model, _) = Build(request => Route(request, Json(HttpStatusCode.Conflict, """{"error":"Item is already reserved."}""")), signedIn: true);
            model.HoldHours = 24;

            var result = await model.OnPostReserveAsync(CancellationToken.None);

            Assert.Contains("Someone else just reserved it", model.Notice);
            Assert.Equal("warn", model.NoticeKind);
            Assert.Equal(ListingId, Assert.IsType<RedirectToPageResult>(result).RouteValues!["id"]);
        }

        [Fact]
        public async Task Sell_Forbidden_ShowsANoAccessMessage()
        {
            var (model, _) = Build(request => Route(request, Json(HttpStatusCode.Forbidden, """{"error":"nope"}""")), signedIn: true);

            await model.OnPostSellAsync(CancellationToken.None);

            Assert.Contains("do not have access", model.Notice);
            Assert.Equal("error", model.NoticeKind);
        }

        [Fact]
        public async Task Release_PostsToTheReleaseEndpointWithNoBody()
        {
            var (model, stub) = Build(request => Route(request, Json(HttpStatusCode.OK, ItemJson("Available"))), signedIn: true);

            await model.OnPostReleaseAsync(CancellationToken.None);

            var post = Assert.Single(stub.Calls, call => call.Method == HttpMethod.Post);
            Assert.Equal($"/api/inventory/{ListingId}/release", post.Path);
            Assert.Equal(string.Empty, post.Body);
        }

        [Fact]
        public async Task Actions_SignedOut_SendToSignInWithoutCallingTheApi()
        {
            var (model, stub) = Build(request => Route(request), signedIn: false);

            var result = await model.OnPostSellAsync(CancellationToken.None);

            Assert.IsType<ChallengeResult>(result);
            Assert.Empty(stub.Calls);
        }

        [Fact]
        public async Task Actions_ApiAnswers401_RaisesTheUnauthorizedExceptionForTheSignInRedirect()
        {
            var (model, _) = Build(request => Route(request, new HttpResponseMessage(HttpStatusCode.Unauthorized)), signedIn: true);

            await Assert.ThrowsAsync<ApiUnauthorizedException>(() => model.OnPostReleaseAsync(CancellationToken.None));
        }

        [Fact]
        public async Task Get_ApiUnreachable_ShowsAMessageInsteadOfFailing()
        {
            var (model, _) = Build(_ => throw new HttpRequestException("down"), signedIn: false);

            await model.OnGetAsync(CancellationToken.None);

            Assert.Null(model.Availability);
            Assert.Equal("error", model.NoticeKind);
        }

        [Fact]
        public async Task Reserve_ApiUnreachable_ShowsAMessageInsteadOfFailing()
        {
            var (model, _) = Build(_ => throw new HttpRequestException("down"), signedIn: true);

            var result = await model.OnPostReserveAsync(CancellationToken.None);

            Assert.IsType<RedirectToPageResult>(result);
            Assert.Contains("Something went wrong", model.Notice);
        }

        [Fact]
        public async Task Get_ListingApiUnreachable_Returns503WithAMessage()
        {
            var (model, _) = Build(_ => new HttpResponseMessage(HttpStatusCode.OK), signedIn: false, listings => listings.Get(ListingId).Returns<ApiResult<ListingItem>>(_ => throw new HttpRequestException("down")));

            var result = await model.OnGetAsync(CancellationToken.None);

            Assert.Equal(StatusCodes.Status503ServiceUnavailable, Assert.IsType<PageResult>(result).StatusCode);
            Assert.Equal("error", model.NoticeKind);
            Assert.Null(model.Listing);
        }
    }
}
