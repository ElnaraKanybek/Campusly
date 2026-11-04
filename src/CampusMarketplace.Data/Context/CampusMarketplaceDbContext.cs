using CampusMarketplace.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusMarketplace.Data.Context
{
    public class CampusMarketplaceDbContext(DbContextOptions<CampusMarketplaceDbContext> options) : DbContext(options)
    {
        public DbSet<Category> Categories => Set<Category>();

        public DbSet<UserProfile> Users => Set<UserProfile>();

        public DbSet<UserCredential> Credentials => Set<UserCredential>();

        public DbSet<RefreshSession> RefreshSessions => Set<RefreshSession>();

        public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();

        public DbSet<Listing> Listings => Set<Listing>();

        public DbSet<ItemAvailability> Availabilities => Set<ItemAvailability>();

        public DbSet<AvailabilityHistory> AvailabilityHistory => Set<AvailabilityHistory>();

        public DbSet<FilterOption> FilterOptions => Set<FilterOption>();

        public DbSet<PriceRangePreset> PriceRanges => Set<PriceRangePreset>();

        public DbSet<MediaAsset> MediaAssets => Set<MediaAsset>();

        public DbSet<Conversation> Conversations => Set<Conversation>();

        public DbSet<Message> Messages => Set<Message>();

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
            configurationBuilder.Properties<DateTime?>().HaveConversion<UtcDateTimeConverter>();
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(CampusMarketplaceDbContext).Assembly);
        }
    }
}
