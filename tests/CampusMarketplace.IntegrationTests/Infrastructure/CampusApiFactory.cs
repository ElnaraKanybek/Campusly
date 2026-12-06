using System.Net.Http.Headers;
using CampusMarketplace.Api;
using CampusMarketplace.Api.Services;
using CampusMarketplace.Data.Context;
using CampusMarketplace.Data.Storage;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Respawn;

namespace CampusMarketplace.IntegrationTests.Infrastructure
{
    // Runs the real API against a throwaway database and the in-test token issuer, so neither the dev
    // database nor Keycloak is ever touched. Set CAMPUSLY_TEST_SQL to a SQL Server connection string
    // (no database name) to run somewhere other than LocalDB, e.g. Docker on macOS.
    public sealed class CampusApiFactory : WebApplicationFactory<Program>
    {
        private const string DatabaseName = "CampusMarketplace_IntegrationTests";
        private const string LocalDb = "Server=(localdb)\\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true";

        private readonly string connectionString = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("CAMPUSLY_TEST_SQL") ?? LocalDb)
        {
            InitialCatalog = DatabaseName,
            TrustServerCertificate = true
        }.ConnectionString;

        private readonly string mediaRoot = Path.Combine(Path.GetTempPath(), "campusly-integration-uploads", Guid.NewGuid().ToString());
        private readonly string pictureRoot = Path.Combine(Path.GetTempPath(), "campusly-integration-pictures", Guid.NewGuid().ToString());
        private readonly SemaphoreSlim respawnerLock = new(1, 1);
        private Respawner? respawner;

        public StorageFaults StorageFaults { get; } = new();

        public HttpClient CreateAnonymousClient()
        {
            return CreateClient();
        }

        public HttpClient CreateClient(string accessToken)
        {
            var client = CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            return client;
        }

        // Clears everything tests wrote. Seeded lookup tables keep their seed rows; a test that edits a
        // seed row (e.g. renames category 1) must put it back itself.
        public async Task ResetDatabaseAsync()
        {
            // Booting the host applies migrations; make sure that happened before the first reset.
            _ = Services;

            using (var context = CreateContext())
            {
                await using (var connection = new SqlConnection(connectionString))
                {
                    await connection.OpenAsync();
                    await respawnerLock.WaitAsync();
                    try
                    {
                        respawner ??= await Respawner.CreateAsync(connection, new RespawnerOptions
                        {
                            DbAdapter = DbAdapter.SqlServer,
                            TablesToIgnore = [.. SeededTables(context).Select(t => new Respawn.Graph.Table(t)), new Respawn.Graph.Table("__EFMigrationsHistory")]
                        });
                    }
                    finally
                    {
                        respawnerLock.Release();
                    }

                    await respawner.ResetAsync(connection);
                }

                await DeleteNonSeedRows(context);
            }
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            // Development applies migrations on startup.
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:CampusMarketplaceDatabase", connectionString);
            builder.UseSetting("Media:StorageRoot", mediaRoot);
            builder.UseSetting("ProfilePicture:StorageRoot", pictureRoot);
            builder.UseSetting("Authentication:Authority", TestTokenIssuer.Issuer);
            builder.UseSetting("Authentication:Audience", TestTokenIssuer.Audience);
            builder.UseSetting("Authentication:RequireHttpsMetadata", "false");

            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton(StorageFaults);
                services.AddKeyedScoped<IFileStorage>(UserService.PictureStorageKey, (provider, _) =>
                    new FaultableFileStorage(new LocalFileStorage(pictureRoot), provider.GetRequiredService<StorageFaults>()));

                // Takes effect once the API registers JWT bearer (#6). A static configuration manager stops
                // the handler from fetching discovery metadata from the (unresolvable) test authority.
                services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
                {
                    var configuration = new OpenIdConnectConfiguration { Issuer = TestTokenIssuer.Issuer };
                    configuration.SigningKeys.Add(TestTokenIssuer.ValidationParameters.IssuerSigningKey);

                    options.Authority = null;
                    options.MetadataAddress = string.Empty;
                    options.Configuration = configuration;
                    options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);

                    var expected = TestTokenIssuer.ValidationParameters;
                    options.TokenValidationParameters.ValidIssuer = expected.ValidIssuer;
                    options.TokenValidationParameters.ValidAudience = expected.ValidAudience;
                    options.TokenValidationParameters.IssuerSigningKey = expected.IssuerSigningKey;
                    options.TokenValidationParameters.ClockSkew = expected.ClockSkew;
                });
            });
        }

        protected override IHost CreateHost(IHostBuilder builder)
        {
            using (var context = CreateContext())
            {
                context.Database.EnsureDeleted();
            }

            return base.CreateHost(builder);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                respawnerLock.Dispose();
                foreach (var root in new[] { mediaRoot, pictureRoot })
                {
                    if (Directory.Exists(root))
                    {
                        Directory.Delete(root, recursive: true);
                    }
                }
            }
        }

        private CampusMarketplaceDbContext CreateContext()
        {
            return new CampusMarketplaceDbContext(new DbContextOptionsBuilder<CampusMarketplaceDbContext>().UseSqlServer(connectionString).Options);
        }

        private static IEnumerable<string> SeededTables(CampusMarketplaceDbContext context)
        {
            return SeededEntityTypes(context).Select(e => e.GetTableName()!).Distinct();
        }

        // Seed data only lives on the design-time model; the runtime model drops it.
        private static IEnumerable<IEntityType> SeededEntityTypes(CampusMarketplaceDbContext context)
        {
            return context.GetService<IDesignTimeModel>().Model.GetEntityTypes().Where(e => e.GetSeedData().Any());
        }

        private static async Task DeleteNonSeedRows(CampusMarketplaceDbContext context)
        {
            foreach (var entityType in SeededEntityTypes(context))
            {
                var keyProperties = entityType.FindPrimaryKey()!.Properties;
                if (keyProperties.Count != 1)
                {
                    throw new NotSupportedException($"Seeded table {entityType.GetTableName()} has a composite key; extend DeleteNonSeedRows before seeding it.");
                }

                var key = keyProperties[0];
                var seedKeys = entityType.GetSeedData().Select(row => row[key.Name]!).ToList();
                var parameters = seedKeys.Select((value, index) => new SqlParameter($"@p{index}", value)).ToArray();
                var table = $"[{entityType.GetSchema() ?? "dbo"}].[{entityType.GetTableName()}]";
                var sql = $"DELETE FROM {table} WHERE [{key.GetColumnName()}] NOT IN ({string.Join(", ", parameters.Select(p => p.ParameterName))})";
                await context.Database.ExecuteSqlRawAsync(sql, parameters);
            }
        }
    }
}
