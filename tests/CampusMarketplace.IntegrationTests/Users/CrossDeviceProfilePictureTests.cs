using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CampusMarketplace.Api.Authorization;
using CampusMarketplace.IntegrationTests.Infrastructure;
using CampusMarketplace.TestSupport;

namespace CampusMarketplace.IntegrationTests.Users
{
    // The Milestone 4 journey: the picture follows the account, not a token. Each "device" signs in on its own
    // (the test issuer mints a new token per sign-in, as Keycloak does) and never receives another device's token.
    [Collection(ApiCollection.Name)]
    public sealed class CrossDeviceProfilePictureTests(CampusApiFactory factory) : IAsyncLifetime
    {
        private static readonly string[] Scopes = [Api.Authorization.Scopes.UsersRead, Api.Authorization.Scopes.UsersWrite];

        private readonly Guid accountId = Guid.NewGuid();

        public Task InitializeAsync()
        {
            return factory.ResetDatabaseAsync();
        }

        public Task DisposeAsync()
        {
            factory.StorageFaults.Clear();
            return Task.CompletedTask;
        }

        [Fact]
        public async Task PictureUploadedOnDeviceA_IsServedToDeviceBAfterAnIndependentSignIn()
        {
            // Device A signs in, creates the profile and uploads a picture.
            var tokenA = TestTokenIssuer.Valid(accountId, Scopes);
            var deviceA = factory.CreateClient(tokenA);
            Assert.Equal(HttpStatusCode.Created, (await deviceA.PostAsJsonAsync("/api/users", new { firstName = "Riley", lastName = "Park", campus = "Downtown" })).StatusCode);
            var uploaded = TestImages.Png(1024);
            Assert.Equal(HttpStatusCode.OK, (await ProfilePictureEndpointsTests.Put(deviceA, uploaded, "image/png")).StatusCode);

            // Device B signs in on its own: a different token for the same account, and a different client with no shared state.
            var tokenB = TestTokenIssuer.Valid(accountId, Scopes);
            Assert.NotEqual(tokenA, tokenB);
            var deviceB = factory.CreateClient(tokenB);

            var profile = await deviceB.GetFromJsonAsync<JsonElement>("/api/users/me");
            var picture = await deviceB.GetAsync("/api/users/me/picture");

            Assert.Equal(accountId, profile.GetProperty("id").GetGuid());
            Assert.True(profile.GetProperty("hasProfilePicture").GetBoolean());
            Assert.Equal(HttpStatusCode.OK, picture.StatusCode);
            Assert.Equal("image/png", picture.Content.Headers.ContentType?.MediaType);
            Assert.Equal(uploaded, await picture.Content.ReadAsByteArrayAsync());
        }

        [Fact]
        public async Task ChangeOnDeviceA_IsSeenByDeviceBOnItsNextRequest()
        {
            var deviceA = await SignedInDevice(createProfile: true);
            var deviceB = await SignedInDevice();
            var first = TestImages.Jpeg(600);
            var second = TestImages.Webp(700);

            await ProfilePictureEndpointsTests.Put(deviceA, first, "image/jpeg");
            Assert.Equal(first, await deviceB.GetByteArrayAsync("/api/users/me/picture"));

            await ProfilePictureEndpointsTests.Put(deviceA, second, "image/webp");
            var seenByB = await deviceB.GetAsync("/api/users/me/picture");

            Assert.Equal("image/webp", seenByB.Content.Headers.ContentType?.MediaType);
            Assert.Equal(second, await seenByB.Content.ReadAsByteArrayAsync());
        }

        [Fact]
        public async Task RemovalOnDeviceA_IsSeenByDeviceB()
        {
            var deviceA = await SignedInDevice(createProfile: true);
            var deviceB = await SignedInDevice();
            await ProfilePictureEndpointsTests.Put(deviceA, TestImages.Png(), "image/png");

            Assert.Equal(HttpStatusCode.NoContent, (await deviceA.DeleteAsync("/api/users/me/picture")).StatusCode);

            Assert.Equal(HttpStatusCode.NotFound, (await deviceB.GetAsync("/api/users/me/picture")).StatusCode);
            Assert.False((await deviceB.GetFromJsonAsync<JsonElement>("/api/users/me")).GetProperty("hasProfilePicture").GetBoolean());
        }

        [Fact]
        public async Task SigningOutOfDeviceA_RemovesItsAccessButNotDeviceBs()
        {
            var deviceA = await SignedInDevice(createProfile: true);
            var deviceB = await SignedInDevice();
            var uploaded = TestImages.Png(512);
            await ProfilePictureEndpointsTests.Put(deviceA, uploaded, "image/png");

            // Signing out discards device A's token. Without it, the same client is an anonymous caller.
            deviceA.DefaultRequestHeaders.Authorization = null;

            Assert.Equal(HttpStatusCode.Unauthorized, (await deviceA.GetAsync("/api/users/me/picture")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await ProfilePictureEndpointsTests.Put(deviceA, TestImages.Jpeg(), "image/jpeg")).StatusCode);
            Assert.Equal(uploaded, await deviceB.GetByteArrayAsync("/api/users/me/picture"));
        }

        [Fact]
        public async Task ExpiredTokenOnADevice_IsRejectedAndAFreshSignInRecoversTheSamePicture()
        {
            var deviceA = await SignedInDevice(createProfile: true);
            var uploaded = TestImages.Png(512);
            await ProfilePictureEndpointsTests.Put(deviceA, uploaded, "image/png");

            var stale = factory.CreateClient(TestTokenIssuer.Expired(accountId, Scopes));
            Assert.Equal(HttpStatusCode.Unauthorized, (await stale.GetAsync("/api/users/me/picture")).StatusCode);

            var signedInAgain = await SignedInDevice();
            Assert.Equal(uploaded, await signedInAgain.GetByteArrayAsync("/api/users/me/picture"));
        }

        [Fact]
        public async Task AnotherAccountOnAnyDevice_CannotReadOrReplaceThePicture()
        {
            var deviceA = await SignedInDevice(createProfile: true);
            var owners = TestImages.Png(512);
            await ProfilePictureEndpointsTests.Put(deviceA, owners, "image/png");

            var mallory = factory.CreateClient(TestTokenIssuer.Valid(Guid.NewGuid(), Scopes));
            await mallory.PostAsJsonAsync("/api/users", new { firstName = "Mallory", lastName = "Other", campus = "Downtown" });

            Assert.Equal(HttpStatusCode.NotFound, (await mallory.GetAsync("/api/users/me/picture")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await ProfilePictureEndpointsTests.Put(mallory, TestImages.Jpeg(300), "image/jpeg")).StatusCode);

            var deviceB = await SignedInDevice();
            Assert.Equal(owners, await deviceB.GetByteArrayAsync("/api/users/me/picture"));
        }

        [Fact]
        public async Task DeviceB_WhileStorageIsDown_GetsAGenericErrorAndRecoversWhenItReturns()
        {
            var deviceA = await SignedInDevice(createProfile: true);
            var uploaded = TestImages.Png(512);
            await ProfilePictureEndpointsTests.Put(deviceA, uploaded, "image/png");
            var deviceB = await SignedInDevice();

            factory.StorageFaults.FailOpen = true;
            var failed = await deviceB.GetAsync("/api/users/me/picture");
            factory.StorageFaults.Clear();

            Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
            Assert.DoesNotContain("hunter2", await failed.Content.ReadAsStringAsync());
            Assert.Equal(uploaded, await deviceB.GetByteArrayAsync("/api/users/me/picture"));
        }

        private async Task<HttpClient> SignedInDevice(bool createProfile = false)
        {
            var device = factory.CreateClient(TestTokenIssuer.Valid(accountId, Scopes));
            if (createProfile)
            {
                var created = await device.PostAsJsonAsync("/api/users", new { firstName = "Riley", lastName = "Park", campus = "Downtown" });
                Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            }

            return device;
        }
    }
}
