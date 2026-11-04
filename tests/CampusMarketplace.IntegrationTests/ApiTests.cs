using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace CampusMarketplace.IntegrationTests
{
    [Collection(ApiCollection.Name)]
    public sealed class ApiTests(CampusMarketplaceApiFactory factory) : ApiTestBase(factory)
    {
        [Fact]
        public async Task Health_DatabaseReachable_ReturnsHealthy()
        {
            var response = await Client.GetAsync("/health");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("Healthy", (await ReadJson(response)).GetProperty("status").GetString());
        }

        [Fact]
        public async Task GetCategories_FreshDatabase_IncludesSeededCategories()
        {
            var categories = await Client.GetFromJsonAsync<JsonElement>("/api/categories");

            Assert.True(categories.GetArrayLength() >= 6);
        }

        [Fact]
        public async Task UpdateListing_AfterSale_Returns409()
        {
            var seller = await SignUp("Seller");
            var buyer = await SignUp("Buyer");
            var listingId = await CreateListing(seller);

            var reserve = await Send(HttpMethod.Post, $"/api/inventory/{listingId}/reserve", buyer.Token("inventory.write"), new { holdHours = 24 });
            Assert.Equal(HttpStatusCode.OK, reserve.StatusCode);
            Assert.Equal(buyer.ProfileId, (await ReadJson(reserve)).GetProperty("reservedByUserId").GetGuid());

            var editWhileReserved = await Send(HttpMethod.Put, $"/api/listings/{listingId}", seller.Token("listings.write"), ListingBody("TI-84 Plus calculator (reserved)", 55m));
            Assert.Equal(HttpStatusCode.OK, editWhileReserved.StatusCode);

            var buyerCannotSell = await Send(HttpMethod.Post, $"/api/inventory/{listingId}/sell", buyer.Token("inventory.write"));
            Assert.Equal(HttpStatusCode.Forbidden, buyerCannotSell.StatusCode);

            var sell = await Send(HttpMethod.Post, $"/api/inventory/{listingId}/sell", seller.Token("inventory.write"));
            Assert.Equal(HttpStatusCode.OK, sell.StatusCode);

            var editAfterSale = await Send(HttpMethod.Put, $"/api/listings/{listingId}", seller.Token("listings.write"), ListingBody("TI-84 Plus calculator (sold)", 10m));
            Assert.Equal(HttpStatusCode.Conflict, editAfterSale.StatusCode);
            Assert.Equal("This listing has been sold and can no longer be edited.", (await ReadJson(editAfterSale)).GetProperty("error").GetString());
        }

        [Fact]
        public async Task Conversation_BuyerAndSeller_ExchangeMessagesAsTokenSubjects()
        {
            var seller = await SignUp("Seller");
            var buyer = await SignUp("Buyer");
            var outsider = await SignUp("Outsider");
            var listingId = await CreateListing(seller);

            var start = await Send(HttpMethod.Post, "/api/conversations", buyer.Token("messages.write"), new { listingId, initialMessage = "Still available?" });
            Assert.Equal(HttpStatusCode.Created, start.StatusCode);
            var conversation = await ReadJson(start);
            var conversationId = conversation.GetProperty("id").GetGuid();
            Assert.Equal(buyer.ProfileId, conversation.GetProperty("buyerId").GetGuid());

            var reply = await Send(HttpMethod.Post, $"/api/conversations/{conversationId}/messages", seller.Token("messages.write"), new { body = "Yes!" });
            Assert.Equal(HttpStatusCode.Created, reply.StatusCode);
            Assert.Equal(seller.ProfileId, (await ReadJson(reply)).GetProperty("senderId").GetGuid());

            var outsiderRead = await Send(HttpMethod.Get, $"/api/conversations/{conversationId}/messages", outsider.Token("messages.read"));
            Assert.Equal(HttpStatusCode.Forbidden, outsiderRead.StatusCode);

            var buyerRead = await Send(HttpMethod.Get, $"/api/conversations/{conversationId}/messages", buyer.Token("messages.read"));
            Assert.Equal(HttpStatusCode.OK, buyerRead.StatusCode);
            Assert.Equal(2, (await ReadJson(buyerRead)).GetArrayLength());
        }
    }
}
