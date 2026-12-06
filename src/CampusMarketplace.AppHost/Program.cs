using Aspire.Hosting;

var builder = DistributedApplication.CreateBuilder(args);

var catalogDb = builder.AddSqlServer("catalog-sql")
    .WithDataVolume("campusly-catalog-data")
    .AddDatabase("catalog-db");
var listingsDb = builder.AddSqlServer("listings-sql")
    .WithDataVolume("campusly-listings-data")
    .AddDatabase("listings-db");
var messagingDb = builder.AddSqlServer("messaging-sql")
    .WithDataVolume("campusly-messaging-data")
    .AddDatabase("messaging-db");

var catalog = builder.AddDotnetProject("catalog", "../CampusMarketplace.Catalog.Api/CampusMarketplace.Catalog.Api.csproj")
    .WithReference(catalogDb)
    .WithExternalHttpEndpoints();
var listings = builder.AddDotnetProject("listings", "../CampusMarketplace.Listings.Api/CampusMarketplace.Listings.Api.csproj")
    .WithReference(listingsDb)
    .WithReference(catalog)
    .WithEnvironment("Services__Catalog", "https+http://catalog")
    .WithExternalHttpEndpoints();
var messaging = builder.AddDotnetProject("messaging", "../CampusMarketplace.Messaging.Api/CampusMarketplace.Messaging.Api.csproj")
    .WithReference(messagingDb)
    .WithReference(catalog)
    .WithReference(listings)
    .WithEnvironment("Services__Catalog", "https+http://catalog")
    .WithEnvironment("Services__Listings", "https+http://listings")
    .WithExternalHttpEndpoints();

builder.AddDotnetProject("client", "../CampusMarketplace.Client/CampusMarketplace.Client.csproj")
    .WithReference(catalog)
    .WithReference(listings)
    .WithReference(messaging)
    .WithEnvironment("Api__CatalogBaseUrl", "https+http://catalog")
    .WithEnvironment("Api__ListingsBaseUrl", "https+http://listings")
    .WithEnvironment("Api__MessagingBaseUrl", "https+http://messaging")
    .WithExternalHttpEndpoints();

builder.Build().Run();
