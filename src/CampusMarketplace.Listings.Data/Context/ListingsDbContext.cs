using CampusMarketplace.Listings.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusMarketplace.Listings.Data.Context
{
    public class ListingsDbContext(DbContextOptions<ListingsDbContext> options) : DbContext(options)
    {
        public DbSet<Listing> Listings => Set<Listing>();

        public DbSet<ItemAvailability> Availabilities => Set<ItemAvailability>();

        public DbSet<AvailabilityHistory> AvailabilityHistory => Set<AvailabilityHistory>();

        public DbSet<MediaAsset> MediaAssets => Set<MediaAsset>();

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
            configurationBuilder.Properties<DateTime?>().HaveConversion<UtcDateTimeConverter>();
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(ListingsDbContext).Assembly);
        }
    }
}
