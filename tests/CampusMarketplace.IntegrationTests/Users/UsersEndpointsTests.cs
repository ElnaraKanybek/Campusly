using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CampusMarketplace.IntegrationTests.Infrastructure;

namespace CampusMarketplace.IntegrationTests.Users
{
    [Collection(ApiCollection.Name)]
    public sealed class UsersEndpointsTests(CampusApiFactory factory) : IAsyncLifetime
    {
        private static readonly object Profile = new { firstName = "Riley", lastName = "Park", campus = "Downtown" };

        public Task InitializeAsync()
        {
            return factory.ResetDatabaseAsync();
        }

        public Task DisposeAsync()
        {
            return Task.CompletedTask;
        }

        [Fact]
        public async Task Create_FirstProfile_Returns201AndSecondReturns409()
        {
            var id = Guid.NewGuid();
            var client = factory.CreateClient(TestTokenIssuer.Valid(id, "users.write"));

            var first = await client.PostAsJsonAsync("/api/users", Profile);
            var second = await client.PostAsJsonAsync("/api/users", Profile);

            Assert.Equal(HttpStatusCode.Created, first.StatusCode);
            Assert.Equal(id.ToString(), (await first.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString());
            Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        }

        [Fact]
        public async Task Create_InvalidProfile_Returns400WithError()
        {
            var client = factory.CreateClient(TestTokenIssuer.Valid(Guid.NewGuid(), "users.write"));

            var response = await client.PostAsJsonAsync("/api/users", new { firstName = " ", lastName = "Park", campus = "Downtown" });

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.True((await response.Content.ReadFromJsonAsync<JsonElement>()).TryGetProperty("error", out _));
        }

        [Fact]
        public async Task Me_WithoutProfile_Returns404WithGuidance()
        {
            var client = factory.CreateClient(TestTokenIssuer.Valid(Guid.NewGuid(), "users.read"));

            var response = await client.GetAsync("/api/users/me");

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Contains("Create one", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString());
        }

        [Fact]
        public async Task Me_WithProfile_Returns200()
        {
            var id = Guid.NewGuid();
            await factory.CreateClient(TestTokenIssuer.Valid(id, "users.write")).PostAsJsonAsync("/api/users", Profile);

            var response = await factory.CreateClient(TestTokenIssuer.Valid(id, "users.read")).GetAsync("/api/users/me");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("Riley", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("firstName").GetString());
        }

        [Fact]
        public async Task Summary_NoToken_ReturnsOnlyIdNameAndCampus()
        {
            var id = Guid.NewGuid();
            await factory.CreateClient(TestTokenIssuer.Valid(id, "users.write")).PostAsJsonAsync("/api/users", Profile);

            var response = await factory.CreateAnonymousClient().GetAsync($"/api/users/{id}/summary");
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(["campus", "firstName", "id", "lastName"], body.EnumerateObject().Select(p => p.Name).Order().ToArray());
        }

        [Fact]
        public async Task Update_AnotherUsersProfile_Returns403()
        {
            var owner = Guid.NewGuid();
            await factory.CreateClient(TestTokenIssuer.Valid(owner, "users.write")).PostAsJsonAsync("/api/users", Profile);
            var intruder = factory.CreateClient(TestTokenIssuer.Valid(Guid.NewGuid(), "users.write"));

            var response = await intruder.PutAsJsonAsync($"/api/users/{owner}", Profile);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Fact]
        public async Task Delete_AnotherUsersProfile_Returns403()
        {
            var owner = Guid.NewGuid();
            await factory.CreateClient(TestTokenIssuer.Valid(owner, "users.write")).PostAsJsonAsync("/api/users", Profile);
            var intruder = factory.CreateClient(TestTokenIssuer.Valid(Guid.NewGuid(), "users.write"));

            var response = await intruder.DeleteAsync($"/api/users/{owner}");

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Fact]
        public async Task Update_UnknownId_Returns404()
        {
            var client = factory.CreateClient(TestTokenIssuer.Valid(Guid.NewGuid(), "users.write"));

            var response = await client.PutAsJsonAsync($"/api/users/{Guid.NewGuid()}", Profile);

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task Delete_OwnProfile_Returns204ThenProfileIsNotFound()
        {
            var id = Guid.NewGuid();
            var writer = factory.CreateClient(TestTokenIssuer.Valid(id, "users.write"));
            await writer.PostAsJsonAsync("/api/users", Profile);

            var deleted = await writer.DeleteAsync($"/api/users/{id}");
            var again = await writer.DeleteAsync($"/api/users/{id}");
            var read = await factory.CreateClient(TestTokenIssuer.Valid(id, "users.read")).GetAsync($"/api/users/{id}");

            Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
        }

        [Fact]
        public async Task Create_NoToken_Returns401()
        {
            var response = await factory.CreateAnonymousClient().PostAsJsonAsync("/api/users", Profile);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Fact]
        public async Task Create_ReadOnlyToken_Returns403()
        {
            var client = factory.CreateClient(TestTokenIssuer.Valid(Guid.NewGuid(), "users.read"));

            var response = await client.PostAsJsonAsync("/api/users", Profile);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Fact]
        public async Task Create_WrongAudienceToken_Returns401()
        {
            var client = factory.CreateClient(TestTokenIssuer.WrongAudience(Guid.NewGuid(), "users.write"));

            var response = await client.PostAsJsonAsync("/api/users", Profile);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Fact]
        public async Task Create_ThenMe_ReturnsTheSameProfile()
        {
            var id = Guid.NewGuid();
            var created = await factory.CreateClient(TestTokenIssuer.Valid(id, "users.write")).PostAsJsonAsync("/api/users", Profile);

            var me = await factory.CreateClient(TestTokenIssuer.Valid(id, "users.read")).GetFromJsonAsync<JsonElement>("/api/users/me");

            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            Assert.Equal(id.ToString(), me.GetProperty("id").GetString());
            Assert.Equal("Park", me.GetProperty("lastName").GetString());
        }

        [Fact]
        public async Task Create_BodyWithAnotherUsersEmail_StoresTokenEmail()
        {
            var id = Guid.NewGuid();
            var client = factory.CreateClient(TestTokenIssuer.Valid(id, "users.write"));

            var response = await client.PostAsJsonAsync("/api/users", new { firstName = "Riley", lastName = "Park", campus = "Downtown", email = "victim@example.edu" });
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            Assert.Equal($"{id:N}@example.edu", body.GetProperty("email").GetString());
        }

        [Fact]
        public async Task Update_BodyWithAnotherUsersEmail_KeepsStoredEmail()
        {
            var id = Guid.NewGuid();
            var writer = factory.CreateClient(TestTokenIssuer.Valid(id, "users.write"));
            await writer.PostAsJsonAsync("/api/users", Profile);

            var response = await writer.PutAsJsonAsync($"/api/users/{id}", new { firstName = "Riley", lastName = "Park", campus = "North", email = "victim@example.edu" });
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal($"{id:N}@example.edu", body.GetProperty("email").GetString());
        }
    }
}
