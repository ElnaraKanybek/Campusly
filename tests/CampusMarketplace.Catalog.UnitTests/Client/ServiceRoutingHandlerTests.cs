using CampusMarketplace.Client.Services;

namespace CampusMarketplace.Catalog.UnitTests.Client
{
    public class ServiceRoutingHandlerTests
    {
        private static readonly Uri Catalog = new("http://localhost:5101/");
        private static readonly Uri Listings = new("http://localhost:5102/");
        private static readonly Uri Messaging = new("http://localhost:5103/");
        private readonly ServiceRoutingHandler handler = new(Catalog, Listings, Messaging);

        [Theory]
        [InlineData("api/users/me", "http://localhost:5101/")]
        [InlineData("api/categories/1", "http://localhost:5101/")]
        [InlineData("api/filters/options", "http://localhost:5101/")]
        [InlineData("api/listings", "http://localhost:5102/")]
        [InlineData("api/inventory/123", "http://localhost:5102/")]
        [InlineData("api/search?q=book", "http://localhost:5102/")]
        [InlineData("api/media/123/content", "http://localhost:5102/")]
        [InlineData("api/conversations", "http://localhost:5103/")]
        public void ResolveBaseUri_RoutesEachFeaturePrefixToItsOwningService(string path, string expectedBase)
        {
            var resolved = handler.ResolveBaseUri(path);

            Assert.Equal(new Uri(expectedBase), resolved);
        }
    }
}
