using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace CampusMarketplace.IntegrationTests
{
    public abstract class ApiTestBase(CampusMarketplaceApiFactory factory)
    {
        protected HttpClient Client { get; } = factory.CreateClient();

        protected async Task<HttpResponseMessage> Send(HttpMethod method, string url, string? token = null, object? body = null)
        {
            using var request = new HttpRequestMessage(method, url);
            if (token is not null)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }

            if (body is not null)
            {
                request.Content = JsonContent.Create(body);
            }

            return await Client.SendAsync(request);
        }

        // A signed-in person who has created their marketplace profile. Scopes are chosen per request via Token().
        protected async Task<TestUser> SignUp(string firstName = "Test")
        {
            var user = new TestUser(Guid.NewGuid().ToString());
            var response = await Send(HttpMethod.Post, "/api/users", user.Token("users.write"), new { firstName, lastName = "Tester", campus = "Downtown" });

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            user.ProfileId = (await ReadJson(response)).GetProperty("id").GetGuid();
            return user;
        }

        protected async Task<Guid> CreateListing(TestUser seller, string title = "TI-84 Plus calculator")
        {
            var response = await Send(HttpMethod.Post, "/api/listings", seller.Token("listings.write"), ListingBody(title, 60m));

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return (await ReadJson(response)).GetProperty("id").GetGuid();
        }

        protected static object ListingBody(string title, decimal price)
        {
            return new
            {
                title,
                description = "Works perfectly, new batteries.",
                price,
                condition = "Good",
                categoryId = 1,
                campus = "Downtown"
            };
        }

        protected static async Task<JsonElement> ReadJson(HttpResponseMessage response)
        {
            return await response.Content.ReadFromJsonAsync<JsonElement>();
        }

        protected sealed class TestUser(string subject)
        {
            public string Subject { get; } = subject;

            public Guid ProfileId { get; set; }

            public string Token(string scopes)
            {
                return TestTokens.Create(scopes, Subject);
            }
        }
    }
}
