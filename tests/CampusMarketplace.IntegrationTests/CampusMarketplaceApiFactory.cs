using CampusMarketplace.Api;
using CampusMarketplace.Data.Context;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace CampusMarketplace.IntegrationTests
{
    // Runs the real API against a throwaway LocalDB database so the dev database is never touched.
    public sealed class CampusMarketplaceApiFactory : WebApplicationFactory<Program>
    {
        private const string ConnectionString = "Server=(localdb)\\MSSQLLocalDB;Database=CampusMarketplace_IntegrationTests;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true";

        private readonly string mediaRoot = Path.Combine(Path.GetTempPath(), "campusly-integration-uploads", Guid.NewGuid().ToString());

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            // Development applies migrations on startup.
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:CampusMarketplaceDatabase", ConnectionString);
            builder.UseSetting("Media:StorageRoot", mediaRoot);
            builder.UseSetting("Authentication:Authority", TestTokens.Issuer);
            builder.UseSetting("Authentication:Audience", TestTokens.Audience);

            builder.ConfigureTestServices(services =>
            {
                // Replaces only the discovery document (issuer + signing keys) that would come from the identity provider.
                // The production JwtBearer handler and its validation parameters are left untouched.
                services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
                {
                    var configuration = new OpenIdConnectConfiguration { Issuer = TestTokens.Issuer };
                    configuration.SigningKeys.Add(TestTokens.SigningKey);
                    options.Configuration = configuration;
                });
            });
        }

        protected override IHost CreateHost(IHostBuilder builder)
        {
            var options = new DbContextOptionsBuilder<CampusMarketplaceDbContext>().UseSqlServer(ConnectionString).Options;
            using (var context = new CampusMarketplaceDbContext(options))
            {
                context.Database.EnsureDeleted();
            }

            return base.CreateHost(builder);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing && Directory.Exists(mediaRoot))
            {
                Directory.Delete(mediaRoot, recursive: true);
            }
        }
    }

    // One factory (and one database) shared by every test class; the classes run sequentially.
    [CollectionDefinition(Name)]
    public sealed class ApiCollection : ICollectionFixture<CampusMarketplaceApiFactory>
    {
        public const string Name = "api";
    }
}
