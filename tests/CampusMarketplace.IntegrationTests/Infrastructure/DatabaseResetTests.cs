using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace CampusMarketplace.IntegrationTests.Infrastructure
{
    [Collection(ApiCollection.Name)]
    public sealed class DatabaseResetTests(CampusApiFactory factory)
    {
        [Fact]
        public async Task ResetDatabaseAsync_AfterWrites_KeepsOnlySeedRows()
        {
            var admin = factory.CreateClient(TestTokenIssuer.Valid(Guid.NewGuid(), "catalog.admin"));
            var seeded = (await admin.GetFromJsonAsync<JsonElement>("/api/categories?includeInactive=true")).GetArrayLength();
            var created = await admin.PostAsJsonAsync("/api/categories", new { name = $"Reset check {Guid.NewGuid():N}", description = "Removed by reset" });
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            var createdId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

            await factory.ResetDatabaseAsync();

            var after = await admin.GetFromJsonAsync<JsonElement>("/api/categories?includeInactive=true");
            Assert.Equal(seeded, after.GetArrayLength());
            Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/categories/{createdId}")).StatusCode);
        }
    }
}
