using System.Net;
using CampusMarketplace.Client.Api;
using CampusMarketplace.Client.Models;
using CampusMarketplace.Client.Pages;
using CampusMarketplace.Client.Pages.Listings;
using CampusMarketplace.Client.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using NSubstitute;

namespace CampusMarketplace.Catalog.UnitTests.Client
{
    public class ListingPagesTests
    {
        private static readonly Guid MyId = Guid.NewGuid();
        private static readonly Guid ListingId = Guid.NewGuid();
        private static readonly UserItem Me = new(MyId, "me@example.edu", "Riley", "Park", "Downtown", null, null, true, DateTime.UtcNow);

        private readonly IListingsApi listings = Substitute.For<IListingsApi>();
        private readonly IUsersApi users = Substitute.For<IUsersApi>();
        private readonly IMediaApi media = Substitute.For<IMediaApi>();
        private readonly IAvailabilityApi availability = Substitute.For<IAvailabilityApi>();
        private static readonly MediaLimits Limits = new(8, 5 * 1024 * 1024, ["image/jpeg", "image/png", "image/webp"]);

        public ListingPagesTests()
        {
            media.GetByListing(Arg.Any<Guid>()).Returns(new ApiResult<List<MediaItem>>(HttpStatusCode.OK, []));
        }

        private static ApiResult<T> Result<T>(HttpStatusCode status, T? value = default, string? error = null)
        {
            return new ApiResult<T>(status, value, error);
        }

        private static ListingItem Listing(Guid? id = null)
        {
            return new ListingItem(id ?? ListingId, "Calculus", "Stewart", 45m, "LikeNew", 3, MyId, "Downtown", DateTime.UtcNow, DateTime.UtcNow);
        }

        private static ListingForm Filled()
        {
            return new ListingForm { Title = "Calculus", Description = "Stewart", Price = 45m, Condition = "Good", CategoryId = 3, Campus = "Downtown" };
        }

        private DetailModel NewDetail(string apiAddress)
        {
            var api = new ApiClient(new HttpClient(new MissingAvailabilityHandler()) { BaseAddress = new Uri("http://api.test/") });
            return new DetailModel(listings, users, media, new ApiLocation(apiAddress), new InventoryClient(api), api, TimeProvider.System) { Id = ListingId };
        }

        private sealed class MissingAvailabilityHandler : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            }
        }

        private CreateModel NewCreate()
        {
            return new CreateModel(listings) { Form = Filled() };
        }

        private EditModel NewEdit()
        {
            return new EditModel(listings, availability, media, new ApiLocation("http://api.test"), Limits) { Id = ListingId, Form = Filled() };
        }

        private void SoldStatus(string status)
        {
            availability.GetBatch(Arg.Any<IEnumerable<Guid>>()).Returns(Result(HttpStatusCode.OK, new List<AvailabilityItem> { new(ListingId, status) }));
        }

        // Create

        [Fact]
        public async Task Create_Valid_SendsTheFormAndRedirectsToTheNewListing()
        {
            listings.Create(Arg.Any<CreateListingBody>()).Returns(Result(HttpStatusCode.Created, Listing()));

            var result = await NewCreate().OnPost();

            var redirect = Assert.IsType<RedirectToPageResult>(result);
            Assert.Equal("/Listings/Detail", redirect.PageName);
            Assert.Equal(ListingId, redirect.RouteValues!["id"]);
            await listings.Received(1).Create(Arg.Is<CreateListingBody>(b => b.Title == "Calculus" && b.Price == 45m && b.Condition == "Good" && b.CategoryId == 3 && b.Campus == "Downtown"));
        }

        [Fact]
        public void Create_Body_HasNoSellerField()
        {
            var fields = typeof(CreateListingBody).GetProperties().Select(p => p.Name).Concat(typeof(UpdateListingBody).GetProperties().Select(p => p.Name));

            Assert.DoesNotContain(fields, name => name.Contains("Seller", StringComparison.OrdinalIgnoreCase) || name.Contains("User", StringComparison.OrdinalIgnoreCase));
        }

        [Fact]
        public async Task Create_ApiRejectsIt_ShowsTheApiMessageBesideTheForm()
        {
            listings.Create(Arg.Any<CreateListingBody>()).Returns(Result<ListingItem>(HttpStatusCode.BadRequest, error: "Title must be 3-100 characters."));
            var page = NewCreate();

            var result = await page.OnPost();

            Assert.IsType<PageResult>(result);
            Assert.Equal("Title must be 3-100 characters.", page.Error);
            Assert.Equal("Calculus", page.Form.Title);
        }

        [Fact]
        public async Task Create_NoPrice_ShowsAHintWithoutCallingTheApi()
        {
            var page = NewCreate();
            page.Form.Price = null;

            await page.OnPost();

            Assert.Contains("price", page.Error);
            await listings.DidNotReceive().Create(Arg.Any<CreateListingBody>());
        }

        [Fact]
        public async Task Create_NoCategory_ShowsAHintWithoutCallingTheApi()
        {
            var page = NewCreate();
            page.Form.CategoryId = null;

            await page.OnPost();

            Assert.Contains("category", page.Error);
            await listings.DidNotReceive().Create(Arg.Any<CreateListingBody>());
        }

        [Fact]
        public async Task Create_NoProfileYet_OffersToCreateOne()
        {
            listings.Create(Arg.Any<CreateListingBody>()).Returns(Result<ListingItem>(HttpStatusCode.NotFound, error: "You don't have a profile yet."));
            var page = NewCreate();

            await page.OnPost();

            Assert.True(page.NoProfile);
            Assert.Equal("You don't have a profile yet.", page.Error);
        }

        [Fact]
        public async Task Create_Forbidden_ShowsANoAccessMessage()
        {
            listings.Create(Arg.Any<CreateListingBody>()).Returns(Result<ListingItem>(HttpStatusCode.Forbidden));
            var page = NewCreate();

            await page.OnPost();

            Assert.Contains("not allowed", page.Error);
        }

        // Edit

        [Fact]
        public async Task EditGet_OwnListing_FillsTheForm()
        {
            listings.Get(ListingId).Returns(Result(HttpStatusCode.OK, Listing()));
            SoldStatus("Available");
            var page = NewEdit();

            var result = await page.OnGet();

            Assert.IsType<PageResult>(result);
            Assert.Equal("Calculus", page.Form.Title);
            Assert.Equal("LikeNew", page.Form.Condition);
            Assert.Equal(3, page.Form.CategoryId);
            Assert.False(page.Sold);
        }

        [Fact]
        public async Task EditGet_SoldListing_IsReadOnly()
        {
            listings.Get(ListingId).Returns(Result(HttpStatusCode.OK, Listing()));
            SoldStatus("Sold");
            var page = NewEdit();

            await page.OnGet();

            Assert.True(page.Sold);
        }

        [Fact]
        public async Task EditGet_ReservedListing_StaysEditable()
        {
            listings.Get(ListingId).Returns(Result(HttpStatusCode.OK, Listing()));
            SoldStatus("Reserved");
            var page = NewEdit();

            await page.OnGet();

            Assert.False(page.Sold);
        }

        [Fact]
        public async Task EditGet_Unknown_IsNotFound()
        {
            listings.Get(ListingId).Returns(Result<ListingItem>(HttpStatusCode.NotFound));

            var result = await NewEdit().OnGet();

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task EditPost_Valid_SavesAndReturnsToTheListing()
        {
            listings.Update(ListingId, Arg.Any<UpdateListingBody>()).Returns(Result(HttpStatusCode.OK, Listing()));

            var result = await NewEdit().OnPost();

            Assert.Equal("/Listings/Detail", Assert.IsType<RedirectToPageResult>(result).PageName);
        }

        [Fact]
        public async Task EditPost_Sold_ExplainsTheItemWasSold()
        {
            listings.Update(ListingId, Arg.Any<UpdateListingBody>()).Returns(Result<ListingItem>(HttpStatusCode.Conflict, error: "This listing has been sold and can no longer be edited."));
            var page = NewEdit();

            await page.OnPost();

            Assert.True(page.Sold);
            Assert.Equal("This listing has been sold and can no longer be edited.", page.Error);
        }

        [Fact]
        public async Task EditPost_NotYours_ShowsTheNoAccessMessage()
        {
            listings.Update(ListingId, Arg.Any<UpdateListingBody>()).Returns(Result<ListingItem>(HttpStatusCode.Forbidden));
            var page = NewEdit();

            await page.OnPost();

            Assert.True(page.NoAccess);
        }

        [Fact]
        public async Task EditPost_Gone_IsNotFound()
        {
            listings.Update(ListingId, Arg.Any<UpdateListingBody>()).Returns(Result<ListingItem>(HttpStatusCode.NotFound));

            var result = await NewEdit().OnPost();

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public async Task EditPost_BadRequest_ShowsTheApiMessage()
        {
            listings.Update(ListingId, Arg.Any<UpdateListingBody>()).Returns(Result<ListingItem>(HttpStatusCode.BadRequest, error: "Price must be between 0 and 100000."));
            var page = NewEdit();

            await page.OnPost();

            Assert.Equal("Price must be between 0 and 100000.", page.Error);
            Assert.False(page.Sold);
        }

        // My listings

        private MyListingsModel NewMine()
        {
            return new MyListingsModel(users, listings, availability);
        }

        [Fact]
        public async Task Mine_NoProfile_GoesToCreateProfile()
        {
            users.GetMe().Returns(Result<UserItem>(HttpStatusCode.NotFound));

            var result = await NewMine().OnGet();

            Assert.Equal("/Profile/Create", Assert.IsType<RedirectToPageResult>(result).PageName);
        }

        [Fact]
        public async Task Mine_AsksForTheCallersOwnListings()
        {
            users.GetMe().Returns(Result(HttpStatusCode.OK, Me));
            listings.GetBySeller(MyId).Returns(Result(HttpStatusCode.OK, new List<ListingItem>()));

            await NewMine().OnGet();

            await listings.Received(1).GetBySeller(MyId);
        }

        [Fact]
        public async Task Mine_MarksSoldListingsReadOnly()
        {
            var soldId = Guid.NewGuid();
            users.GetMe().Returns(Result(HttpStatusCode.OK, Me));
            listings.GetBySeller(MyId).Returns(Result(HttpStatusCode.OK, new List<ListingItem> { Listing(), Listing(soldId) }));
            availability.GetBatch(Arg.Any<IEnumerable<Guid>>()).Returns(Result(HttpStatusCode.OK, new List<AvailabilityItem> { new(ListingId, "Available"), new(soldId, "Sold") }));
            var page = NewMine();

            await page.OnGet();

            Assert.False(page.Rows.Single(r => r.Listing.Id == ListingId).Sold);
            Assert.True(page.Rows.Single(r => r.Listing.Id == soldId).Sold);
        }

        [Fact]
        public async Task Mine_AvailabilityDown_StillListsEverythingAsEditable()
        {
            users.GetMe().Returns(Result(HttpStatusCode.OK, Me));
            listings.GetBySeller(MyId).Returns(Result(HttpStatusCode.OK, new List<ListingItem> { Listing() }));
            availability.GetBatch(Arg.Any<IEnumerable<Guid>>()).Returns(Result<List<AvailabilityItem>>(HttpStatusCode.InternalServerError));
            var page = NewMine();

            await page.OnGet();

            Assert.False(Assert.Single(page.Rows).Sold);
        }

        [Fact]
        public async Task Mine_Empty_SkipsTheAvailabilityCall()
        {
            users.GetMe().Returns(Result(HttpStatusCode.OK, Me));
            listings.GetBySeller(MyId).Returns(Result(HttpStatusCode.OK, new List<ListingItem>()));

            await NewMine().OnGet();

            await availability.DidNotReceive().GetBatch(Arg.Any<IEnumerable<Guid>>());
        }

        [Fact]
        public async Task Mine_ListingsFail_ShowsAMessage()
        {
            users.GetMe().Returns(Result(HttpStatusCode.OK, Me));
            listings.GetBySeller(MyId).Returns(Result<List<ListingItem>>(HttpStatusCode.InternalServerError));
            var page = NewMine();

            await page.OnGet();

            Assert.NotNull(page.Error);
            Assert.Empty(page.Rows);
        }

        [Theory]
        [InlineData(HttpStatusCode.NoContent, "Listing deleted.", "notice")]
        [InlineData(HttpStatusCode.Forbidden, "That is not your listing, so you cannot delete it.", "error")]
        [InlineData(HttpStatusCode.NotFound, "That listing no longer exists.", "error")]
        public async Task Mine_Delete_ReportsEachOutcome(HttpStatusCode status, string message, string kind)
        {
            listings.Delete(ListingId).Returns(Result<object>(status));
            var page = NewMine();

            var result = await page.OnPostDelete(ListingId);

            Assert.Equal("/MyListings", Assert.IsType<RedirectToPageResult>(result).PageName);
            Assert.Equal(message, page.Notice);
            Assert.Equal(kind, page.NoticeKind);
        }

        // Detail

        [Fact]
        public async Task Detail_ShowsPhotosInDisplayOrderFromTheApiAddress()
        {
            listings.Get(ListingId).Returns(Result(HttpStatusCode.OK, Listing()));
            users.GetSummary(MyId).Returns(Result(HttpStatusCode.OK, new UserSummary(MyId, "Riley", "Park", "Downtown")));
            var first = Guid.NewGuid();
            var second = Guid.NewGuid();
            media.GetByListing(ListingId).Returns(Result(HttpStatusCode.OK, new List<MediaItem>
            {
                new(second, ListingId, "b.jpg", "image/jpeg", 10, 1, DateTime.UtcNow, $"/api/media/{second}/content"),
                new(first, ListingId, "a.jpg", "image/jpeg", 10, 0, DateTime.UtcNow, $"/api/media/{first}/content")
            }));
            var page = NewDetail("http://api.test/");

            await page.OnGetAsync(CancellationToken.None);

            Assert.Equal([$"http://api.test/api/media/{first}/content", $"http://api.test/api/media/{second}/content"], page.Photos.Select(p => p.Url));
        }

        [Fact]
        public async Task Detail_PhotosFail_StillShowsTheListing()
        {
            listings.Get(ListingId).Returns(Result(HttpStatusCode.OK, Listing()));
            users.GetSummary(MyId).Returns(Result<UserSummary>(HttpStatusCode.NotFound));
            media.GetByListing(ListingId).Returns(Result<List<MediaItem>>(HttpStatusCode.InternalServerError));
            var page = NewDetail("http://api.test");

            var result = await page.OnGetAsync(CancellationToken.None);

            Assert.IsType<PageResult>(result);
            Assert.NotNull(page.Listing);
            Assert.Empty(page.Photos);
        }

        [Theory]
        [InlineData("LikeNew", "Like new")]
        [InlineData("Good", "Good")]
        [InlineData("Unheard", "Unheard")]
        public void Detail_ConditionLabel_IsReadable(string condition, string label)
        {
            Assert.Equal(label, DetailModel.ConditionLabel(condition));
        }
    }
}
