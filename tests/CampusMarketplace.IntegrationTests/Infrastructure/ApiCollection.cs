namespace CampusMarketplace.IntegrationTests.Infrastructure
{
    // Every class that hits the database shares one factory and runs serially: they share one database,
    // and ResetDatabaseAsync before each test would wipe a parallel test's data.
    [CollectionDefinition(Name)]
    public sealed class ApiCollection : ICollectionFixture<CampusApiFactory>
    {
        public const string Name = "Api";
    }
}
