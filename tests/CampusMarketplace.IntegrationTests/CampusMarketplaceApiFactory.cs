using CampusMarketplace.Api;
using CampusMarketplace.Data.Context;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace CampusMarketplace.IntegrationTests
{
    // Runs the real API against a throwaway LocalDB database so the dev database is never touched.
    public sealed class CampusMarketplaceApiFactory : WebApplicationFactory<Program>
    {
        private const string ConnectionString = "Server=(localdb)\\MSSQLLocalDB;Database=CampusMarketplace_IntegrationTests;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true";

        private readonly string mediaRoot = Path.Combine(Path.GetTempPath(), "campusly-integration-uploads", Guid.NewGuid().ToString());

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            // Development applies migrations on startup and supplies the dev-only JWT signing key.
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:CampusMarketplaceDatabase", ConnectionString);
            builder.UseSetting("Media:StorageRoot", mediaRoot);
            builder.ConfigureServices(services => services.AddSingleton<IStartupFilter, TestCallerStartupFilter>());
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
}
