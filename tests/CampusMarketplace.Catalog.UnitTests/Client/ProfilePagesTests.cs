using System.Net;
using CampusMarketplace.Client.Api;
using CampusMarketplace.Client.Models;
using CampusMarketplace.Client.Pages.Profile;
using CampusMarketplace.Client.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using NSubstitute;

namespace CampusMarketplace.Catalog.UnitTests.Client
{
    public class ProfilePagesTests
    {
        private static readonly Guid MyId = Guid.NewGuid();
        private static readonly UserItem Me = new(MyId, "me@example.edu", "Riley", "Park", "Downtown", "555", "Hi", true, DateTime.UtcNow);

        private readonly IUsersApi users = Substitute.For<IUsersApi>();

        private static ApiResult<T> Result<T>(HttpStatusCode status, T? value = default, string? error = null)
        {
            return new ApiResult<T>(status, value, error);
        }

        private static ProfileForm Filled()
        {
            return new ProfileForm { FirstName = "Riley", LastName = "Park", Campus = "Downtown", PhoneNumber = "555", Bio = "Hi" };
        }

        // /profile: the router page

        [Fact]
        public async Task Index_NoProfileYet_RedirectsToCreate()
        {
            users.GetMe().Returns(Result<UserItem>(HttpStatusCode.NotFound));

            var result = await new IndexModel(users).OnGet();

            Assert.Equal("/Profile/Create", Assert.IsType<RedirectToPageResult>(result).PageName);
        }

        [Fact]
        public async Task Index_ExistingProfile_RedirectsToEdit()
        {
            users.GetMe().Returns(Result(HttpStatusCode.OK, Me));

            var result = await new IndexModel(users).OnGet();

            Assert.Equal("/Profile/Edit", Assert.IsType<RedirectToPageResult>(result).PageName);
        }

        [Fact]
        public async Task Index_Forbidden_ShowsNoAccess()
        {
            users.GetMe().Returns(Result<UserItem>(HttpStatusCode.Forbidden));
            var page = new IndexModel(users);

            var result = await page.OnGet();

            Assert.IsType<PageResult>(result);
            Assert.True(page.NoAccess);
        }

        // Create

        [Fact]
        public async Task CreateGet_AlreadyHasProfile_RedirectsToEdit()
        {
            users.GetMe().Returns(Result(HttpStatusCode.OK, Me));

            var result = await new CreateModel(users).OnGet();

            Assert.Equal("/Profile/Edit", Assert.IsType<RedirectToPageResult>(result).PageName);
        }

        [Fact]
        public async Task CreateGet_NoProfile_ShowsTheForm()
        {
            users.GetMe().Returns(Result<UserItem>(HttpStatusCode.NotFound));

            Assert.IsType<PageResult>(await new CreateModel(users).OnGet());
        }

        [Fact]
        public async Task CreatePost_Success_SendsOnlyTheEditableFieldsAndRedirectsToEdit()
        {
            users.Create(Arg.Any<CreateUserBody>()).Returns(Result(HttpStatusCode.Created, Me));
            var page = new CreateModel(users) { Form = Filled() };

            var result = await page.OnPost();

            var redirect = Assert.IsType<RedirectToPageResult>(result);
            Assert.Equal("/Profile/Edit", redirect.PageName);
            Assert.Equal(true, redirect.RouteValues!["created"]);
            await users.Received(1).Create(new CreateUserBody("Riley", "Park", "Downtown", "555", "Hi"));
        }

        [Fact]
        public async Task CreatePost_Conflict_OpensEditInsteadOfFailing()
        {
            users.Create(Arg.Any<CreateUserBody>()).Returns(Result<UserItem>(HttpStatusCode.Conflict, error: "You already have a profile."));

            var result = await new CreateModel(users) { Form = Filled() }.OnPost();

            var redirect = Assert.IsType<RedirectToPageResult>(result);
            Assert.Equal("/Profile/Edit", redirect.PageName);
            Assert.Equal(true, redirect.RouteValues!["exists"]);
        }

        [Fact]
        public async Task CreatePost_BadRequest_ShowsTheApiMessageNextToTheForm()
        {
            users.Create(Arg.Any<CreateUserBody>()).Returns(Result<UserItem>(HttpStatusCode.BadRequest, error: "Bio cannot exceed 500 characters."));
            var page = new CreateModel(users) { Form = Filled() };

            var result = await page.OnPost();

            Assert.IsType<PageResult>(result);
            Assert.Equal("Bio cannot exceed 500 characters.", page.Error);
            Assert.False(page.NoAccess);
        }

        [Fact]
        public async Task CreatePost_BlankFields_AreSentAsEmptyStringsSoTheApiCanReject()
        {
            users.Create(Arg.Any<CreateUserBody>()).Returns(Result<UserItem>(HttpStatusCode.BadRequest, error: "First name is required and cannot exceed 50 characters."));

            await new CreateModel(users).OnPost();

            await users.Received(1).Create(new CreateUserBody(string.Empty, string.Empty, string.Empty, null, null));
        }

        [Fact]
        public async Task CreatePost_Forbidden_ShowsNoAccessMessage()
        {
            users.Create(Arg.Any<CreateUserBody>()).Returns(Result<UserItem>(HttpStatusCode.Forbidden));
            var page = new CreateModel(users) { Form = Filled() };

            await page.OnPost();

            Assert.True(page.NoAccess);
            Assert.Null(page.Error);
        }

        // Edit

        [Fact]
        public async Task EditGet_NoProfile_RedirectsToCreate()
        {
            users.GetMe().Returns(Result<UserItem>(HttpStatusCode.NotFound));

            var result = await new EditModel(users).OnGet();

            Assert.Equal("/Profile/Create", Assert.IsType<RedirectToPageResult>(result).PageName);
        }

        [Fact]
        public async Task EditGet_ExistingProfile_FillsTheFormFromTheApi()
        {
            users.GetMe().Returns(Result(HttpStatusCode.OK, Me));
            var page = new EditModel(users);

            var result = await page.OnGet();

            Assert.IsType<PageResult>(result);
            Assert.Equal("me@example.edu", page.Email);
            Assert.Equal("Riley", page.Form.FirstName);
            Assert.Equal("Downtown", page.Form.Campus);
            Assert.Equal("Hi", page.Form.Bio);
        }

        [Fact]
        public async Task EditPost_Success_UpdatesTheCallersOwnIdAndRedirectsSoReloadShowsTheSavedValues()
        {
            users.GetMe().Returns(Result(HttpStatusCode.OK, Me));
            users.Update(MyId, Arg.Any<UpdateUserBody>()).Returns(Result(HttpStatusCode.OK, Me));
            var page = new EditModel(users) { Form = new ProfileForm { FirstName = "Sam", LastName = "Lee", Campus = "North" } };

            var result = await page.OnPost();

            var redirect = Assert.IsType<RedirectToPageResult>(result);
            Assert.Equal("/Profile/Edit", redirect.PageName);
            Assert.Equal(true, redirect.RouteValues!["saved"]);
            await users.Received(1).Update(MyId, new UpdateUserBody("Sam", "Lee", "North", null, null));
        }

        [Fact]
        public async Task EditPost_BadRequest_ShowsTheApiMessageAndKeepsTheUsersInput()
        {
            users.GetMe().Returns(Result(HttpStatusCode.OK, Me));
            users.Update(MyId, Arg.Any<UpdateUserBody>()).Returns(Result<UserItem>(HttpStatusCode.BadRequest, error: "Phone number cannot exceed 20 characters."));
            var page = new EditModel(users) { Form = new ProfileForm { FirstName = "Sam", LastName = "Lee", Campus = "North", PhoneNumber = new string('1', 21) } };

            var result = await page.OnPost();

            Assert.IsType<PageResult>(result);
            Assert.Equal("Phone number cannot exceed 20 characters.", page.Error);
            Assert.Equal(new string('1', 21), page.Form.PhoneNumber);
        }

        [Fact]
        public async Task EditPost_Forbidden_ShowsNoAccess()
        {
            users.GetMe().Returns(Result(HttpStatusCode.OK, Me));
            users.Update(MyId, Arg.Any<UpdateUserBody>()).Returns(Result<UserItem>(HttpStatusCode.Forbidden));
            var page = new EditModel(users) { Form = Filled() };

            await page.OnPost();

            Assert.True(page.NoAccess);
        }

        [Fact]
        public async Task EditPost_ProfileGone_RedirectsToCreateWithoutUpdating()
        {
            users.GetMe().Returns(Result<UserItem>(HttpStatusCode.NotFound));

            var result = await new EditModel(users) { Form = Filled() }.OnPost();

            Assert.Equal("/Profile/Create", Assert.IsType<RedirectToPageResult>(result).PageName);
            await users.DidNotReceive().Update(Arg.Any<Guid>(), Arg.Any<UpdateUserBody>());
        }
    }
}
