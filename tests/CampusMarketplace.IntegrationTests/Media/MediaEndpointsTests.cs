using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CampusMarketplace.Api.Authorization;
using CampusMarketplace.Data.Storage;
using CampusMarketplace.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace CampusMarketplace.IntegrationTests.Media
{
    // Uploads go through the real endpoints into the factory's temp storage root, which is deleted with the factory.
    [Collection(ApiCollection.Name)]
    public sealed class MediaEndpointsTests(CampusApiFactory factory) : IAsyncLifetime
    {
        private static readonly byte[] Jpeg = File.ReadAllBytes(SampleImagePath());

        private readonly Guid sellerId = Guid.NewGuid();
        private HttpClient seller = null!;
        private Guid listingId;

        public async Task InitializeAsync()
        {
            await factory.ResetDatabaseAsync();
            seller = factory.CreateClient(TestTokenIssuer.Valid(sellerId, Scopes.UsersWrite, Scopes.ListingsWrite));

            var profile = await seller.PostAsJsonAsync("/api/users", new { firstName = "Riley", lastName = "Park", campus = "Downtown" });
            Assert.Equal(HttpStatusCode.Created, profile.StatusCode);

            var created = await seller.PostAsJsonAsync("/api/listings", new
            {
                title = "Calculus textbook",
                description = "Lightly highlighted.",
                price = 45m,
                condition = "Good",
                categoryId = 1,
                campus = "Downtown"
            });
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            listingId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        }

        public Task DisposeAsync()
        {
            return Task.CompletedTask;
        }

        [Fact]
        public async Task Upload_AsSeller_Returns201AndContentIsPublicAndIdentical()
        {
            var response = await Upload(seller, listingId, Jpeg);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var asset = await response.Content.ReadFromJsonAsync<JsonElement>();
            var id = asset.GetProperty("id").GetGuid();
            Assert.Equal(listingId, asset.GetProperty("listingId").GetGuid());
            Assert.Equal("image/jpeg", asset.GetProperty("contentType").GetString());
            Assert.Equal(Jpeg.Length, asset.GetProperty("sizeBytes").GetInt64());
            Assert.Equal(1, asset.GetProperty("displayOrder").GetInt32());

            var anonymous = factory.CreateAnonymousClient();
            var content = await anonymous.GetAsync($"/api/media/{id}/content");
            Assert.Equal(HttpStatusCode.OK, content.StatusCode);
            Assert.Equal("image/jpeg", content.Content.Headers.ContentType?.MediaType);
            Assert.Equal(Jpeg, await content.Content.ReadAsByteArrayAsync());
        }

        [Fact]
        public async Task Reads_NoToken_ArePublic()
        {
            var id = await UploadOne();
            var anonymous = factory.CreateAnonymousClient();

            var list = await anonymous.GetFromJsonAsync<JsonElement>($"/api/media/listings/{listingId}");
            var one = await anonymous.GetAsync($"/api/media/{id}");

            Assert.Equal(1, list.GetArrayLength());
            Assert.Equal(HttpStatusCode.OK, one.StatusCode);
        }

        [Fact]
        public async Task Reads_ExpiredToken_StillServed()
        {
            var id = await UploadOne();

            var response = await factory.CreateClient(TestTokenIssuer.Expired(Guid.NewGuid())).GetAsync($"/api/media/{id}/content");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task Upload_NoToken_Returns401()
        {
            var response = await Upload(factory.CreateAnonymousClient(), listingId, Jpeg);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Fact]
        public async Task Upload_TokenWithoutListingsWrite_Returns403()
        {
            var client = factory.CreateClient(TestTokenIssuer.Valid(sellerId, Scopes.MessagesWrite));

            var response = await Upload(client, listingId, Jpeg);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Fact]
        public async Task Upload_AnotherSeller_Returns403AndStoresNothing()
        {
            var other = factory.CreateClient(TestTokenIssuer.Valid(Guid.NewGuid(), Scopes.UsersWrite, Scopes.ListingsWrite));

            var response = await Upload(other, listingId, Jpeg);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            var list = await factory.CreateAnonymousClient().GetFromJsonAsync<JsonElement>($"/api/media/listings/{listingId}");
            Assert.Equal(0, list.GetArrayLength());
        }

        [Fact]
        public async Task Upload_UnknownListing_Returns404()
        {
            var response = await Upload(seller, Guid.NewGuid(), Jpeg);

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task Upload_SoftDeletedListing_Returns404()
        {
            Assert.Equal(HttpStatusCode.NoContent, (await seller.DeleteAsync($"/api/listings/{listingId}")).StatusCode);

            var response = await Upload(seller, listingId, Jpeg);

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Theory]
        [InlineData("text", "image/jpeg")]
        [InlineData("png-as-jpeg", "image/jpeg")]
        [InlineData("jpeg-as-gif", "image/gif")]
        [InlineData("jpeg-as-pdf", "application/pdf")]
        [InlineData("empty", "image/jpeg")]
        public async Task Upload_BadFile_Returns400(string kind, string claimedType)
        {
            byte[] bytes = kind switch
            {
                "text" => "this is plain text, not an image"u8.ToArray(),
                "png-as-jpeg" => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0],
                "empty" => [],
                _ => Jpeg
            };

            var response = await Upload(seller, listingId, bytes, "bad.jpg", claimedType);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("error").GetString()));
        }

        [Fact]
        public async Task Upload_FileOverFiveMegabytes_Returns400()
        {
            var big = new byte[5 * 1024 * 1024 + 1];
            Jpeg.AsSpan(0, 4).CopyTo(big);

            var response = await Upload(seller, listingId, big);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task Upload_NinthImage_Returns400()
        {
            for (var i = 0; i < 8; i++)
            {
                Assert.Equal(HttpStatusCode.Created, (await Upload(seller, listingId, Jpeg)).StatusCode);
            }

            var ninth = await Upload(seller, listingId, Jpeg);

            Assert.Equal(HttpStatusCode.BadRequest, ninth.StatusCode);
            var body = await ninth.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("A listing can have at most 8 images.", body.GetProperty("error").GetString());
        }

        [Fact]
        public async Task Reorder_AsSeller_IsPersistedAndRenumbered()
        {
            var first = await UploadOne();
            var second = await UploadOne();
            var third = await UploadOne();

            var response = await seller.PutAsJsonAsync($"/api/media/listings/{listingId}/order", new { orderedIds = new[] { third, first, second } });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var list = await factory.CreateAnonymousClient().GetFromJsonAsync<JsonElement>($"/api/media/listings/{listingId}");
            Assert.Equal([third, first, second], list.EnumerateArray().Select(a => a.GetProperty("id").GetGuid()));
            Assert.Equal([1, 2, 3], list.EnumerateArray().Select(a => a.GetProperty("displayOrder").GetInt32()));
        }

        [Fact]
        public async Task Reorder_MissingOrDuplicateImage_Returns400AndKeepsTheOrder()
        {
            var first = await UploadOne();
            var second = await UploadOne();

            var missing = await seller.PutAsJsonAsync($"/api/media/listings/{listingId}/order", new { orderedIds = new[] { second } });
            var duplicate = await seller.PutAsJsonAsync($"/api/media/listings/{listingId}/order", new { orderedIds = new[] { second, second } });

            Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
            var list = await factory.CreateAnonymousClient().GetFromJsonAsync<JsonElement>($"/api/media/listings/{listingId}");
            Assert.Equal([first, second], list.EnumerateArray().Select(a => a.GetProperty("id").GetGuid()));
        }

        [Fact]
        public async Task Reorder_AuthAndOwnership_Returns401And403And404()
        {
            var id = await UploadOne();
            var body = new { orderedIds = new[] { id } };
            var url = $"/api/media/listings/{listingId}/order";
            var other = factory.CreateClient(TestTokenIssuer.Valid(Guid.NewGuid(), Scopes.ListingsWrite));

            Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateAnonymousClient().PutAsJsonAsync(url, body)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await other.PutAsJsonAsync(url, body)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await seller.PutAsJsonAsync($"/api/media/listings/{Guid.NewGuid()}/order", body)).StatusCode);
        }

        [Fact]
        public async Task Delete_AsSeller_RemovesTheRecordAndTheFile()
        {
            var id = await UploadOne();
            Assert.True(StoredFileExists(id));

            var response = await seller.DeleteAsync($"/api/media/{id}");

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateAnonymousClient().GetAsync($"/api/media/{id}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateAnonymousClient().GetAsync($"/api/media/{id}/content")).StatusCode);
            Assert.False(StoredFileExists(id));
        }

        [Fact]
        public async Task Delete_AuthAndOwnership_Returns401And403And404AndKeepsTheImage()
        {
            var id = await UploadOne();
            var other = factory.CreateClient(TestTokenIssuer.Valid(Guid.NewGuid(), Scopes.ListingsWrite));

            Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateAnonymousClient().DeleteAsync($"/api/media/{id}")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await other.DeleteAsync($"/api/media/{id}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await seller.DeleteAsync($"/api/media/{Guid.NewGuid()}")).StatusCode);

            Assert.Equal(HttpStatusCode.OK, (await factory.CreateAnonymousClient().GetAsync($"/api/media/{id}")).StatusCode);
            Assert.True(StoredFileExists(id));
        }

        private async Task<Guid> UploadOne()
        {
            var response = await Upload(seller, listingId, Jpeg);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        }

        private static async Task<HttpResponseMessage> Upload(HttpClient client, Guid listingId, byte[] bytes, string fileName = "textbook.jpg", string contentType = "image/jpeg")
        {
            var file = new ByteArrayContent(bytes);
            file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
            return await client.PostAsync($"/api/media/listings/{listingId}", new MultipartFormDataContent { { file, "file", fileName } });
        }

        // The stored name is generated as {id}.jpg, so the test can check the file itself and not only the record.
        private bool StoredFileExists(Guid assetId)
        {
            using var scope = factory.Services.CreateScope();
            using var stream = scope.ServiceProvider.GetRequiredService<IFileStorage>().Open(listingId, $"{assetId}.jpg");
            return stream is not null;
        }

        private static string SampleImagePath()
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "CampusMarketplace.sln")))
            {
                directory = directory.Parent;
            }

            return Path.Combine(directory?.FullName ?? throw new DirectoryNotFoundException("CampusMarketplace.sln not found above the test output."), "docs", "sample-images", "textbook.jpg");
        }
    }
}
