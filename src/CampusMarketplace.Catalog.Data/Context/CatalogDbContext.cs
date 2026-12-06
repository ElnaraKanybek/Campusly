using CampusMarketplace.Catalog.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusMarketplace.Catalog.Data.Context
{
    public class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : DbContext(options)
    {
        public DbSet<Category> Categories => Set<Category>();

        public DbSet<UserProfile> Users => Set<UserProfile>();

        public DbSet<FilterOption> FilterOptions => Set<FilterOption>();

        public DbSet<PriceRangePreset> PriceRanges => Set<PriceRangePreset>();

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
            configurationBuilder.Properties<DateTime?>().HaveConversion<UtcDateTimeConverter>();
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(CatalogDbContext).Assembly);
        }
    }
}
