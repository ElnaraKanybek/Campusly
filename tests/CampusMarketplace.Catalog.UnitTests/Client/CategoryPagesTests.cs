using System.Net;
using CampusMarketplace.Client.Api;
using CampusMarketplace.Client.Components;
using CampusMarketplace.Client.Models;
using CampusMarketplace.Client.Pages.Admin;
using CampusMarketplace.Client.Pages.Listings;
using CampusMarketplace.Client.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using NSubstitute;

namespace CampusMarketplace.Catalog.UnitTests.Client
{
    public class CategoryPagesTests
    {
        private static readonly CategoryItem Books = new(1, "Books", "books", "Textbooks", true);
        private static readonly CategoryItem Retired = new(9, "Retired", "retired", "", false);

        private readonly ICategoriesApi categories = Substitute.For<ICategoriesApi>();
        private readonly IAccessTokenScopes scopes = Substitute.For<IAccessTokenScopes>();

        private static IMediaApi NoPhotos()
        {
            var media = Substitute.For<IMediaApi>();
            media.GetByListing(Arg.Any<Guid>()).Returns(new ApiResult<List<MediaItem>>(HttpStatusCode.OK, [], null));
            return media;
        }

        private sealed class MissingAvailabilityHandler : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            }
        }

        private static ApiResult<T> Result<T>(HttpStatusCode status, T? value = default, string? error = null)
        {
            return new ApiResult<T>(status, value, error);
        }

        private static DetailModel ListingDetail(IListingsApi listings, IUsersApi users)
        {
            var api = new ApiClient(new HttpClient(new MissingAvailabilityHandler())
            {
                BaseAddress = new Uri("http://api.test/")
            });
            return new DetailModel(listings, users, NoPhotos(), new ApiLocation("http://api.test"), new InventoryClient(api), api, TimeProvider.System);
        }

        private CategoriesModel Admin(bool isAdmin = true)
        {
            scopes.Has("catalog.admin").Returns(isAdmin);
            categories.GetAll().Returns(Result(HttpStatusCode.OK, new List<CategoryItem> { Retired, Books }));
            return new CategoriesModel(categories, scopes);
        }

        // Category picker

        [Fact]
        public async Task Picker_ShowsActiveCategoriesOnlyInNameOrder()
        {
            categories.GetActive().Returns(Result(HttpStatusCode.OK, new List<CategoryItem>
            {
                new(2, "Electronics", "electronics", "", true),
                Retired,
                Books
            }));

            var view = (ViewViewComponentResult)await new CategoryPickerViewComponent(categories).InvokeAsync(selectedId: 2);
            var model = (CategoryPickerModel)view.ViewData!.Model!;

            Assert.Equal(["Books", "Electronics"], model.Categories.Select(c => c.Name).ToArray());
            Assert.Equal(2, model.SelectedId);
            Assert.False(model.Failed);
        }

        [Fact]
        public async Task Picker_LoadsFromTheApiEveryTime_NothingIsHardCoded()
        {
            categories.GetActive().Returns(Result(HttpStatusCode.OK, new List<CategoryItem>()));

            var view = (ViewViewComponentResult)await new CategoryPickerViewComponent(categories).InvokeAsync();
            var model = (CategoryPickerModel)view.ViewData!.Model!;

            Assert.Empty(model.Categories);
            await categories.Received(1).GetActive();
        }

        [Fact]
        public async Task Picker_ApiFailure_FlagsItInsteadOfShowingAnEmptyList()
        {
            categories.GetActive().Returns(Result<List<CategoryItem>>(HttpStatusCode.InternalServerError));

            var view = (ViewViewComponentResult)await new CategoryPickerViewComponent(categories).InvokeAsync();

            Assert.True(((CategoryPickerModel)view.ViewData!.Model!).Failed);
        }

        // Admin page

        [Fact]
        public async Task AdminGet_WithoutCatalogAdmin_Returns403AndNeverCallsTheApi()
        {
            var page = Admin(isAdmin: false);

            var result = await page.OnGet();

            Assert.Equal(StatusCodes.Status403Forbidden, Assert.IsType<PageResult>(result).StatusCode);
            Assert.True(page.NoAccess);
            await categories.DidNotReceive().GetAll();
        }

        [Fact]
        public async Task AdminGet_WithCatalogAdmin_ListsEveryCategoryIncludingRetiredOnes()
        {
            var page = Admin();

            var result = await page.OnGet();

            Assert.IsType<PageResult>(result);
            Assert.Equal(["Books", "Retired"], page.Items.Select(c => c.Name).ToArray());
            Assert.False(page.NoAccess);
        }

        [Fact]
        public async Task AdminCreate_Success_RedirectsBackToTheList()
        {
            var page = Admin();
            categories.Create(Arg.Any<CreateCategoryBody>()).Returns(Result(HttpStatusCode.Created, Books));

            var result = await page.OnPostCreate("Sports Gear", "Bikes");

            Assert.Equal("/Admin/Categories", Assert.IsType<RedirectToPageResult>(result).PageName);
            await categories.Received(1).Create(new CreateCategoryBody("Sports Gear", "Bikes"));
        }

        [Fact]
        public async Task AdminCreate_DuplicateName_ShowsTheApiMessageInlineWithTheListStillLoaded()
        {
            var page = Admin();
            categories.Create(Arg.Any<CreateCategoryBody>()).Returns(Result<CategoryItem>(HttpStatusCode.Conflict, error: "A category named 'BOOKS' already exists."));

            var result = await page.OnPostCreate("BOOKS", "");

            Assert.IsType<PageResult>(result);
            Assert.Equal("A category named 'BOOKS' already exists.", page.Error);
            Assert.Equal(2, page.Items.Count);
        }

        [Fact]
        public async Task AdminCreate_InvalidName_ShowsTheApiMessageInline()
        {
            var page = Admin();
            categories.Create(Arg.Any<CreateCategoryBody>()).Returns(Result<CategoryItem>(HttpStatusCode.BadRequest, error: "Name must be between 2 and 50 characters."));

            await page.OnPostCreate("a", null);

            Assert.Equal("Name must be between 2 and 50 characters.", page.Error);
            await categories.Received(1).Create(new CreateCategoryBody("a", string.Empty));
        }

        [Fact]
        public async Task AdminRename_Success_SendsTheNewNameAndKeepsTheActiveFlag()
        {
            var page = Admin();
            categories.Update(1, Arg.Any<UpdateCategoryBody>()).Returns(Result(HttpStatusCode.OK, Books));

            var result = await page.OnPostRename(1, "Textbooks", "Course books", isActive: true);

            Assert.IsType<RedirectToPageResult>(result);
            await categories.Received(1).Update(1, new UpdateCategoryBody("Textbooks", "Course books", true));
        }

        [Fact]
        public async Task AdminRename_UncheckedActive_RetiresThroughTheUpdate()
        {
            var page = Admin();
            categories.Update(1, Arg.Any<UpdateCategoryBody>()).Returns(Result(HttpStatusCode.OK, Books));

            await page.OnPostRename(1, "Books", "", isActive: false);

            await categories.Received(1).Update(1, new UpdateCategoryBody("Books", string.Empty, false));
        }

        [Fact]
        public async Task AdminRename_UnknownCategory_ShowsAFriendlyMessage()
        {
            var page = Admin();
            categories.Update(99, Arg.Any<UpdateCategoryBody>()).Returns(Result<CategoryItem>(HttpStatusCode.NotFound));

            await page.OnPostRename(99, "Whatever", "", true);

            Assert.Equal("That category no longer exists.", page.Error);
        }

        [Fact]
        public async Task AdminRetire_Success_RedirectsBackToTheList()
        {
            var page = Admin();
            categories.Retire(1).Returns(Result<object>(HttpStatusCode.NoContent));

            var result = await page.OnPostRetire(1);

            Assert.Equal("/Admin/Categories", Assert.IsType<RedirectToPageResult>(result).PageName);
        }

        [Fact]
        public async Task AdminActions_ApiAnswers403_ShowNoAccess()
        {
            var page = Admin();
            categories.Create(Arg.Any<CreateCategoryBody>()).Returns(Result<CategoryItem>(HttpStatusCode.Forbidden));

            var result = await page.OnPostCreate("Sports", "");

            Assert.Equal(StatusCodes.Status403Forbidden, Assert.IsType<PageResult>(result).StatusCode);
            Assert.True(page.NoAccess);
        }

        [Fact]
        public async Task AdminActions_WithoutCatalogAdmin_NeverReachTheApi()
        {
            var page = Admin(isAdmin: false);

            await page.OnPostCreate("Sports", "");
            await page.OnPostRename(1, "Books", "", true);
            await page.OnPostRetire(1);

            await categories.DidNotReceive().Create(Arg.Any<CreateCategoryBody>());
            await categories.DidNotReceive().Update(Arg.Any<int>(), Arg.Any<UpdateCategoryBody>());
            await categories.DidNotReceive().Retire(Arg.Any<int>());
        }

        // Listing page: public seller summary

        [Fact]
        public async Task ListingDetail_Found_ShowsTheSellerSummary()
        {
            var listings = Substitute.For<IListingsApi>();
            var users = Substitute.For<IUsersApi>();
            var sellerId = Guid.NewGuid();
            var listing = new ListingItem(Guid.NewGuid(), "Calculator", "TI-84", 60m, "Good", 1, sellerId, "Downtown", DateTime.UtcNow, DateTime.UtcNow);
            listings.Get(listing.Id).Returns(Result(HttpStatusCode.OK, listing));
            users.GetSummary(sellerId).Returns(Result(HttpStatusCode.OK, new UserSummary(sellerId, "Sam", "Seller", "Downtown")));
            var page = ListingDetail(listings, users);
            page.Id = listing.Id;

            var result = await page.OnGetAsync(CancellationToken.None);

            Assert.IsType<PageResult>(result);
            Assert.Equal("Calculator", page.Listing!.Title);
            Assert.Equal("Sam", page.Seller!.FirstName);
        }

        [Fact]
        public async Task ListingDetail_SellerSummaryMissing_StillShowsTheListing()
        {
            var listings = Substitute.For<IListingsApi>();
            var users = Substitute.For<IUsersApi>();
            var listing = new ListingItem(Guid.NewGuid(), "Calculator", "TI-84", 60m, "Good", 1, Guid.NewGuid(), "Downtown", DateTime.UtcNow, DateTime.UtcNow);
            listings.Get(listing.Id).Returns(Result(HttpStatusCode.OK, listing));
            users.GetSummary(listing.SellerId).Returns(Result<UserSummary>(HttpStatusCode.NotFound));
            var page = ListingDetail(listings, users);
            page.Id = listing.Id;

            await page.OnGetAsync(CancellationToken.None);

            Assert.NotNull(page.Listing);
            Assert.Null(page.Seller);
        }

        [Fact]
        public async Task ListingDetail_ApiDown_ShowsANoticeInsteadOfFailing()
        {
            var listings = Substitute.For<IListingsApi>();
            var users = Substitute.For<IUsersApi>();
            listings.Get(Arg.Any<Guid>()).Returns(Result<ListingItem>(HttpStatusCode.ServiceUnavailable, error: ApiClient.UnavailableMessage));
            var page = ListingDetail(listings, users);
            page.Id = Guid.NewGuid();

            var result = await page.OnGetAsync(CancellationToken.None);

            Assert.Equal(StatusCodes.Status503ServiceUnavailable, Assert.IsType<PageResult>(result).StatusCode);
            Assert.Null(page.Listing);
            Assert.False(string.IsNullOrEmpty(page.Notice));
            await users.DidNotReceive().GetSummary(Arg.Any<Guid>());
        }

        [Fact]
        public async Task ListingDetail_UnknownListing_ReturnsNotFoundWithoutLookingUpASeller()
        {
            var listings = Substitute.For<IListingsApi>();
            var users = Substitute.For<IUsersApi>();
            listings.Get(Arg.Any<Guid>()).Returns(Result<ListingItem>(HttpStatusCode.NotFound));

            var page = ListingDetail(listings, users);
            page.Id = Guid.NewGuid();
            var result = await page.OnGetAsync(CancellationToken.None);

            Assert.IsType<NotFoundResult>(result);
            await users.DidNotReceive().GetSummary(Arg.Any<Guid>());
        }
    }
}
