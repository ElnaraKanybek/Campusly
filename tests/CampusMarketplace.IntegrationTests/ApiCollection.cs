namespace CampusMarketplace.IntegrationTests
{
    // All HTTP tests share one factory: they use the same throwaway database, which the factory drops on startup.
    [CollectionDefinition(Name)]
    public sealed class ApiCollection : ICollectionFixture<CampusMarketplaceApiFactory>
    {
        public const string Name = "Api";
    }
}
