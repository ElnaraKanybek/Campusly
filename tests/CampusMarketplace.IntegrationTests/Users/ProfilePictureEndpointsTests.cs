using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CampusMarketplace.Api.Authorization;
using CampusMarketplace.IntegrationTests.Infrastructure;
using CampusMarketplace.TestSupport;

namespace CampusMarketplace.IntegrationTests.Users
{
    [Collection(ApiCollection.Name)]
    public sealed class ProfilePictureEndpointsTests(CampusApiFactory factory) : IAsyncLifetime
    {
        private const int MaxBytes = 2 * 1024 * 1024;

        private readonly Guid userId = Guid.NewGuid();
        private HttpClient user = null!;

        public async Task InitializeAsync()
        {
            await factory.ResetDatabaseAsync();
            factory.StorageFaults.Clear();
            user = Client(userId);

            var created = await user.PostAsJsonAsync("/api/users", new { firstName = "Riley", lastName = "Park", campus = "Downtown" });
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        }

        public Task DisposeAsync()
        {
            factory.StorageFaults.Clear();
            return Task.CompletedTask;
        }

        // ---- success and persistence ----

        [Theory]
        [InlineData("image/jpeg")]
        [InlineData("image/png")]
        [InlineData("image/webp")]
        public async Task Put_AllowedImage_Returns200AndTheSameBytesComeBack(string contentType)
        {
            var image = ImageFor(contentType);

            var response = await Put(user, image, contentType);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("hasProfilePicture").GetBoolean());

            var fetched = await user.GetAsync("/api/users/me/picture");
            Assert.Equal(HttpStatusCode.OK, fetched.StatusCode);
            Assert.Equal(contentType, fetched.Content.Headers.ContentType?.MediaType);
            Assert.Equal(image, await fetched.Content.ReadAsByteArrayAsync());
        }

        [Fact]
        public async Task Put_Success_IsPersistedOnTheProfile()
        {
            await Put(user, TestImages.Png(), "image/png");

            var me = await user.GetFromJsonAsync<JsonElement>("/api/users/me");

            Assert.True(me.GetProperty("hasProfilePicture").GetBoolean());
        }

        [Fact]
        public async Task Get_Picture_IsNeverCachedAndNotSniffed()
        {
            await Put(user, TestImages.Jpeg(), "image/jpeg");

            var response = await user.GetAsync("/api/users/me/picture");

            Assert.Contains("no-store", response.Headers.CacheControl?.ToString());
            Assert.Contains("private", response.Headers.CacheControl?.ToString());
            Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        }

        [Fact]
        public async Task Put_SecondUpload_ReplacesTheFirst()
        {
            await Put(user, TestImages.Jpeg(300), "image/jpeg");
            var second = TestImages.Png(400);

            var response = await Put(user, second, "image/png");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var fetched = await user.GetAsync("/api/users/me/picture");
            Assert.Equal("image/png", fetched.Content.Headers.ContentType?.MediaType);
            Assert.Equal(second, await fetched.Content.ReadAsByteArrayAsync());
        }

        [Fact]
        public async Task Put_ExactlyAtTheSizeLimit_Succeeds()
        {
            var response = await Put(user, TestImages.Jpeg(MaxBytes), "image/jpeg");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task Delete_RemovesThePictureAndTheFlag()
        {
            await Put(user, TestImages.Jpeg(), "image/jpeg");

            var deleted = await user.DeleteAsync("/api/users/me/picture");

            Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await user.GetAsync("/api/users/me/picture")).StatusCode);
            Assert.False((await user.GetFromJsonAsync<JsonElement>("/api/users/me")).GetProperty("hasProfilePicture").GetBoolean());
            var second = await user.DeleteAsync("/api/users/me/picture");
            Assert.Equal(HttpStatusCode.NotFound, second.StatusCode);
            Assert.Equal("You have no profile picture.", await ErrorOf(second));
        }

        [Fact]
        public async Task Get_NoPictureYet_Returns404WithError()
        {
            var response = await user.GetAsync("/api/users/me/picture");

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("You have no profile picture.", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString());
        }

        [Fact]
        public async Task Put_CallerHasNoProfile_Returns404()
        {
            var newcomer = Client(Guid.NewGuid());

            var response = await Put(newcomer, TestImages.Png(), "image/png");

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        // ---- rejected uploads never change the saved picture ----

        [Theory]
        [InlineData("image/gif")]
        [InlineData("image/svg+xml")]
        [InlineData("text/html")]
        [InlineData("application/octet-stream")]
        public async Task Put_UnsupportedFormat_Returns400AndKeepsTheSavedPicture(string contentType)
        {
            var original = await SaveOriginal();

            var response = await Put(user, TestImages.Jpeg(), contentType);

            await AssertRejected(response, original);
        }

        [Fact]
        public async Task Put_ScriptClaimingToBeAPng_Returns400AndKeepsTheSavedPicture()
        {
            var original = await SaveOriginal();

            var response = await Put(user, TestImages.NotAnImage(), "image/png");

            await AssertRejected(response, original);
        }

        [Fact]
        public async Task Put_PngBytesLabelledAsJpeg_Returns400AndKeepsTheSavedPicture()
        {
            var original = await SaveOriginal();

            var response = await Put(user, TestImages.Png(), "image/jpeg");

            await AssertRejected(response, original);
        }

        [Fact]
        public async Task Put_TruncatedJpeg_Returns400AndKeepsTheSavedPicture()
        {
            var original = await SaveOriginal();

            var response = await Put(user, TestImages.TruncatedJpeg(), "image/jpeg");

            await AssertRejected(response, original);
        }

        [Fact]
        public async Task Put_TruncatedPng_Returns400AndKeepsTheSavedPicture()
        {
            var original = await SaveOriginal();

            var response = await Put(user, TestImages.TruncatedPng(), "image/png");

            await AssertRejected(response, original);
        }

        [Fact]
        public async Task Put_OneByteOverTheLimit_Returns400AndKeepsTheSavedPicture()
        {
            var original = await SaveOriginal();

            var response = await Put(user, TestImages.Jpeg(MaxBytes + 1), "image/jpeg");

            Assert.Contains("maximum size", await AssertRejected(response, original));
        }

        [Fact]
        public async Task Put_EmptyFile_Returns400AndKeepsTheSavedPicture()
        {
            var original = await SaveOriginal();

            var response = await Put(user, [], "image/png");

            await AssertRejected(response, original);
        }

        [Fact]
        public async Task Put_NoFilePart_Returns400()
        {
            using var form = new MultipartFormDataContent { { new StringContent("hello"), "notfile" } };

            var response = await user.PutAsync("/api/users/me/picture", form);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task Put_RejectedFirstUpload_LeavesTheProfileWithoutAPicture()
        {
            var response = await Put(user, TestImages.NotAnImage(), "image/png");

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.False((await user.GetFromJsonAsync<JsonElement>("/api/users/me")).GetProperty("hasProfilePicture").GetBoolean());
            Assert.Equal(HttpStatusCode.NotFound, (await user.GetAsync("/api/users/me/picture")).StatusCode);
        }

        // ---- authentication and authorization ----

        [Fact]
        public async Task AllPictureRoutes_NoToken_Return401()
        {
            var anonymous = factory.CreateAnonymousClient();

            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/users/me/picture")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await Put(anonymous, TestImages.Png(), "image/png")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.DeleteAsync("/api/users/me/picture")).StatusCode);
        }

        [Fact]
        public async Task Put_ExpiredToken_Returns401AndChangesNothing()
        {
            var expired = factory.CreateClient(TestTokenIssuer.Expired(userId, Scopes.UsersWrite, Scopes.UsersRead));

            var response = await Put(expired, TestImages.Png(), "image/png");

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.False((await user.GetFromJsonAsync<JsonElement>("/api/users/me")).GetProperty("hasProfilePicture").GetBoolean());
        }

        [Fact]
        public async Task Put_TokenForAnotherAudience_Returns401()
        {
            var client = factory.CreateClient(TestTokenIssuer.WrongAudience(userId, Scopes.UsersWrite));

            Assert.Equal(HttpStatusCode.Unauthorized, (await Put(client, TestImages.Png(), "image/png")).StatusCode);
        }

        [Fact]
        public async Task Put_TokenFromAnotherIssuer_Returns401()
        {
            var client = factory.CreateClient(TestTokenIssuer.WrongIssuer(userId, Scopes.UsersWrite));

            Assert.Equal(HttpStatusCode.Unauthorized, (await Put(client, TestImages.Png(), "image/png")).StatusCode);
        }

        [Fact]
        public async Task Put_TokenSignedWithAnUnpinnedAlgorithm_Returns401()
        {
            var client = factory.CreateClient(TestTokenIssuer.WrongAlgorithm(userId, Scopes.UsersWrite));

            Assert.Equal(HttpStatusCode.Unauthorized, (await Put(client, TestImages.Png(), "image/png")).StatusCode);
        }

        [Fact]
        public async Task Put_ReadOnlyScope_Returns403AndChangesNothing()
        {
            var readOnly = factory.CreateClient(TestTokenIssuer.Valid(userId, Scopes.UsersRead));

            var response = await Put(readOnly, TestImages.Png(), "image/png");

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.False((await user.GetFromJsonAsync<JsonElement>("/api/users/me")).GetProperty("hasProfilePicture").GetBoolean());
        }

        [Fact]
        public async Task Delete_ReadOnlyScope_Returns403AndKeepsThePicture()
        {
            await Put(user, TestImages.Png(), "image/png");
            var readOnly = factory.CreateClient(TestTokenIssuer.Valid(userId, Scopes.UsersRead));

            var response = await readOnly.DeleteAsync("/api/users/me/picture");

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await user.GetAsync("/api/users/me/picture")).StatusCode);
        }

        [Fact]
        public async Task Get_WriteOnlyScope_Returns403()
        {
            await Put(user, TestImages.Png(), "image/png");
            var writeOnly = factory.CreateClient(TestTokenIssuer.Valid(userId, Scopes.UsersWrite));

            Assert.Equal(HttpStatusCode.Forbidden, (await writeOnly.GetAsync("/api/users/me/picture")).StatusCode);
        }

        [Fact]
        public async Task Get_ListingsScopeOnly_Returns403()
        {
            var other = factory.CreateClient(TestTokenIssuer.Valid(userId, Scopes.ListingsWrite, Scopes.MessagesRead));

            Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync("/api/users/me/picture")).StatusCode);
        }

        // ---- other users and id tampering ----

        [Fact]
        public async Task Get_AnotherUser_NeverSeesMyPicture()
        {
            await Put(user, TestImages.Png(), "image/png");
            var mallory = await SignedInUser("Mallory");

            var response = await mallory.GetAsync("/api/users/me/picture");

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        }

        [Fact]
        public async Task Put_AnotherUser_ReplacesOnlyTheirOwnPicture()
        {
            var mine = TestImages.Png(300);
            await Put(user, mine, "image/png");
            var mallory = await SignedInUser("Mallory");
            var theirs = TestImages.Jpeg(300);

            var response = await Put(mallory, theirs, "image/jpeg");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(mine, await user.GetByteArrayAsync("/api/users/me/picture"));
            Assert.Equal(theirs, await mallory.GetByteArrayAsync("/api/users/me/picture"));
        }

        [Fact]
        public async Task Delete_AnotherUser_DoesNotRemoveMyPicture()
        {
            await Put(user, TestImages.Png(), "image/png");
            var mallory = await SignedInUser("Mallory");

            var response = await mallory.DeleteAsync("/api/users/me/picture");

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await user.GetAsync("/api/users/me/picture")).StatusCode);
        }

        [Theory]
        [InlineData("GET")]
        [InlineData("PUT")]
        [InlineData("DELETE")]
        public async Task PictureRouteWithSomeoneElsesId_DoesNotExist(string method)
        {
            await Put(user, TestImages.Png(), "image/png");
            var mallory = await SignedInUser("Mallory");

            using var request = new HttpRequestMessage(new HttpMethod(method), $"/api/users/{userId}/picture");
            var response = await mallory.SendAsync(request);

            Assert.True(response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed);
        }

        [Fact]
        public async Task Put_VictimIdInQueryHeaderAndForm_IsIgnoredAndTheCallerIsTheTokenSubject()
        {
            var mine = TestImages.Png(300);
            await Put(user, mine, "image/png");
            var mallory = await SignedInUser("Mallory");
            var theirs = TestImages.Jpeg(300);

            using var form = new MultipartFormDataContent
            {
                { new StringContent(userId.ToString()), "userId" },
                { new StringContent(userId.ToString()), "id" },
                { FilePart(theirs, "image/jpeg"), "file", "avatar.jpg" }
            };
            using var request = new HttpRequestMessage(HttpMethod.Put, $"/api/users/me/picture?userId={userId}&id={userId}") { Content = form };
            request.Headers.Add("X-User-Id", userId.ToString());
            var response = await mallory.SendAsync(request);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(mine, await user.GetByteArrayAsync("/api/users/me/picture"));
            Assert.Equal(theirs, await mallory.GetByteArrayAsync("/api/users/me/picture"));
        }

        [Fact]
        public async Task PublicEndpoints_NeverExposeThePicture()
        {
            await Put(user, TestImages.Png(), "image/png");
            var anonymous = factory.CreateAnonymousClient();

            var summary = await anonymous.GetFromJsonAsync<JsonElement>($"/api/users/{userId}/summary");

            Assert.Equal(["campus", "firstName", "id", "lastName"], summary.EnumerateObject().Select(p => p.Name).Order().ToArray());
        }

        [Fact]
        public async Task ProfileResponse_HoldsNoTokenOrPictureUrl()
        {
            var token = TestTokenIssuer.Valid(userId, Scopes.UsersRead, Scopes.UsersWrite);
            var client = factory.CreateClient(token);
            await Put(client, TestImages.Png(), "image/png");

            var body = await client.GetStringAsync("/api/users/me");

            Assert.DoesNotContain(token, body);
            Assert.DoesNotContain("http", body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Bearer", body, StringComparison.OrdinalIgnoreCase);
        }

        // ---- dependency failures ----

        [Fact]
        public async Task Put_StorageDown_Returns503WithAGenericMessageAndKeepsTheSavedPicture()
        {
            var original = await SaveOriginal();
            factory.StorageFaults.FailSave = true;

            var response = await Put(user, TestImages.Png(), "image/png");

            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            AssertNoInternalsLeaked(await response.Content.ReadAsStringAsync());
            factory.StorageFaults.Clear();
            Assert.Equal(original, await user.GetByteArrayAsync("/api/users/me/picture"));
        }

        [Fact]
        public async Task Put_StorageDownOnFirstUpload_LeavesNoPictureOnTheProfile()
        {
            factory.StorageFaults.FailSave = true;

            var response = await Put(user, TestImages.Png(), "image/png");

            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            Assert.False((await user.GetFromJsonAsync<JsonElement>("/api/users/me")).GetProperty("hasProfilePicture").GetBoolean());
        }

        [Fact]
        public async Task Get_StorageDown_Returns503WithAGenericMessage()
        {
            await Put(user, TestImages.Png(), "image/png");
            factory.StorageFaults.FailOpen = true;

            var response = await user.GetAsync("/api/users/me/picture");

            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            AssertNoInternalsLeaked(await response.Content.ReadAsStringAsync());
        }

        // ---- helpers ----

        private HttpClient Client(Guid subject)
        {
            return factory.CreateClient(TestTokenIssuer.Valid(subject, Scopes.UsersRead, Scopes.UsersWrite));
        }

        private async Task<HttpClient> SignedInUser(string firstName)
        {
            var client = Client(Guid.NewGuid());
            var created = await client.PostAsJsonAsync("/api/users", new { firstName, lastName = "Other", campus = "Downtown" });
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            return client;
        }

        private async Task<byte[]> SaveOriginal()
        {
            var original = TestImages.Jpeg(500);
            Assert.Equal(HttpStatusCode.OK, (await Put(user, original, "image/jpeg")).StatusCode);
            return original;
        }

        // Returns the API's error message after proving the saved picture is exactly what it was before.
        private async Task<string> AssertRejected(HttpResponseMessage response, byte[] original)
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var error = await ErrorOf(response);
            Assert.False(string.IsNullOrWhiteSpace(error));

            var current = await user.GetAsync("/api/users/me/picture");
            Assert.Equal(HttpStatusCode.OK, current.StatusCode);
            Assert.Equal("image/jpeg", current.Content.Headers.ContentType?.MediaType);
            Assert.Equal(original, await current.Content.ReadAsByteArrayAsync());
            Assert.True((await user.GetFromJsonAsync<JsonElement>("/api/users/me")).GetProperty("hasProfilePicture").GetBoolean());
            return error;
        }

        private static async Task<string> ErrorOf(HttpResponseMessage response)
        {
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString() ?? string.Empty;
        }

        private static void AssertNoInternalsLeaked(string body)
        {
            Assert.Contains("unavailable", body);
            Assert.DoesNotContain("hunter2", body);
            Assert.DoesNotContain("fileserver01", body);
            Assert.DoesNotContain("password", body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("svc_campusly", body);
        }

        public static Task<HttpResponseMessage> Put(HttpClient client, byte[] bytes, string contentType)
        {
            var form = new MultipartFormDataContent { { FilePart(bytes, contentType), "file", "avatar" } };
            return client.PutAsync("/api/users/me/picture", form);
        }

        private static ByteArrayContent FilePart(byte[] bytes, string contentType)
        {
            var part = new ByteArrayContent(bytes);
            part.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
            return part;
        }

        private static byte[] ImageFor(string contentType)
        {
            return contentType switch
            {
                "image/jpeg" => TestImages.Jpeg(400),
                "image/png" => TestImages.Png(400),
                _ => TestImages.Webp(400)
            };
        }
    }
}
