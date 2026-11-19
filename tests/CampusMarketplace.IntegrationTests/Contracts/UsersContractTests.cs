using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using CampusMarketplace.Api.Authorization;
using CampusMarketplace.Client.Api;
using CampusMarketplace.Client.Services;
using CampusMarketplace.IntegrationTests.Infrastructure;
using CampusMarketplace.IntegrationTests.Users;
using CampusMarketplace.TestSupport;

namespace CampusMarketplace.IntegrationTests.Contracts
{
    // The Razor Pages client is the API's one service-to-service consumer. These tests run the client's own
    // models and error handling against the real API, so a change on either side that breaks the other fails here.
    [Collection(ApiCollection.Name)]
    public sealed class UsersContractTests(CampusApiFactory factory) : IAsyncLifetime
    {
        private static readonly string[] ProfileFields =
            ["bio", "campus", "createdAt", "email", "firstName", "hasProfilePicture", "id", "isActive", "lastName", "phoneNumber"];

        private readonly Guid userId = Guid.NewGuid();
        private HttpClient http = null!;

        public async Task InitializeAsync()
        {
            await factory.ResetDatabaseAsync();
            factory.StorageFaults.Clear();
            http = factory.CreateClient(TestTokenIssuer.Valid(userId, Scopes.UsersRead, Scopes.UsersWrite));
            var created = await http.PostAsJsonAsync("/api/users", new { firstName = "Riley", lastName = "Park", campus = "Downtown", bio = "Hi" });
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        }

        public Task DisposeAsync()
        {
            factory.StorageFaults.Clear();
            return Task.CompletedTask;
        }

        [Fact]
        public async Task ProfileResponse_HasExactlyTheDocumentedFields()
        {
            var me = await http.GetFromJsonAsync<JsonElement>("/api/users/me");

            Assert.Equal(ProfileFields, me.EnumerateObject().Select(p => p.Name).Order().ToArray());
        }

        [Fact]
        public async Task ClientModel_ReadsTheRealProfileResponse()
        {
            var result = await new UsersApi(new ApiClient(http)).GetMe();

            Assert.True(result.IsSuccess);
            Assert.Equal(userId, result.Value!.Id);
            Assert.Equal("Riley", result.Value.FirstName);
            Assert.Equal("Hi", result.Value.Bio);
            Assert.False(result.Value.HasProfilePicture);
        }

        [Fact]
        public async Task ClientUpload_AgainstTheRealApi_ReturnsTheUpdatedProfile()
        {
            var api = new UsersApi(new ApiClient(http));

            var uploaded = await api.UploadPicture("avatar.png", "image/png", new MemoryStream(TestImages.Png()));
            var me = await api.GetMe();

            Assert.True(uploaded.IsSuccess);
            Assert.True(uploaded.Value!.HasProfilePicture);
            Assert.True(me.Value!.HasProfilePicture);
        }

        [Fact]
        public async Task ClientUpload_OfAFakeImage_IsRejectedWithTheApisMessage()
        {
            var result = await new UsersApi(new ApiClient(http)).UploadPicture("avatar.png", "image/png", new MemoryStream(TestImages.NotAnImage()));

            Assert.True(result.IsBadRequest);
            Assert.Equal("The file content is not a valid image/png image.", result.Error);
        }

        [Fact]
        public async Task PictureResponse_IsAnImageContentTypeNotJson()
        {
            await ProfilePictureEndpointsTests.Put(http, TestImages.Webp(), "image/webp");

            var response = await http.GetAsync("/api/users/me/picture");

            Assert.Equal("image/webp", response.Content.Headers.ContentType?.MediaType);
        }

        [Theory]
        [InlineData(400)]
        [InlineData(404)]
        [InlineData(503)]
        public async Task ErrorResponses_AreAnErrorObjectTheClientCanRead(int status)
        {
            var response = await TriggerError(status);

            Assert.Equal(status, (int)response.StatusCode);
            var body = await response.Content.ReadAsStringAsync();
            Assert.Equal(["error"], JsonNode.Parse(body)!.AsObject().Select(p => p.Key).ToArray());
            Assert.Single(ApiErrorBody.Messages(body));
        }

        [Fact]
        public async Task ClientHandlesAStorageOutageFromTheRealApiWithoutThrowing()
        {
            factory.StorageFaults.FailSave = true;

            var result = await new UsersApi(new ApiClient(http)).UploadPicture("avatar.png", "image/png", new MemoryStream(TestImages.Png()));

            Assert.True(result.IsUnavailable);
            Assert.DoesNotContain("hunter2", string.Join(' ', result.Messages));
            Assert.DoesNotContain("fileserver01", string.Join(' ', result.Messages));
        }

        [Fact]
        public async Task LiveOpenApiDocument_MatchesTheCommittedOne()
        {
            var live = await factory.CreateAnonymousClient().GetStringAsync("/swagger/v1/swagger.json");
            var committed = await File.ReadAllTextAsync(Path.Combine(RepositoryRoot(), "docs", "swagger.json"));

            Assert.True(
                JsonNode.DeepEquals(JsonNode.Parse(live), JsonNode.Parse(committed)),
                "docs/swagger.json is out of date. Regenerate it from /swagger/v1/swagger.json (see CLAUDE.md, step 5).");
        }

        [Fact]
        public async Task LiveOpenApiDocument_DescribesThePictureOperations()
        {
            var document = JsonNode.Parse(await factory.CreateAnonymousClient().GetStringAsync("/swagger/v1/swagger.json"))!;
            var picture = document["paths"]!["/api/Users/me/picture"]!.AsObject();

            Assert.Equal(["delete", "get", "put"], picture.Select(p => p.Key).Order().ToArray());
            Assert.NotNull(picture["put"]!["responses"]!["503"]);
            Assert.NotNull(picture["put"]!["responses"]!["400"]);
            Assert.NotNull(picture["get"]!["responses"]!["503"]);
            Assert.NotNull(picture["put"]!["requestBody"]!["content"]!["multipart/form-data"]);
        }

        private async Task<HttpResponseMessage> TriggerError(int status)
        {
            switch (status)
            {
                case 400:
                    return await ProfilePictureEndpointsTests.Put(http, TestImages.NotAnImage(), "image/png");
                case 404:
                    return await http.GetAsync("/api/users/me/picture");
                default:
                    factory.StorageFaults.FailSave = true;
                    return await ProfilePictureEndpointsTests.Put(http, TestImages.Png(), "image/png");
            }
        }

        private static string RepositoryRoot()
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "CampusMarketplace.sln")))
            {
                directory = directory.Parent;
            }

            return directory?.FullName ?? throw new InvalidOperationException("Could not find CampusMarketplace.sln above the test output.");
        }
    }
}
