using CampusMarketplace.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace CampusMarketplace.Api.Data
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
            modelBuilder.Entity<Category>(entity =>
            {
                entity.HasIndex(c => c.Name).IsUnique();
                entity.HasIndex(c => c.Slug).IsUnique();

                entity.HasData(
                    new Category { Id = 1, Name = "Books", Slug = "books", Description = "Textbooks, novels, and study guides", IsActive = true },
                    new Category { Id = 2, Name = "Electronics", Slug = "electronics", Description = "Laptops, phones, calculators, accessories", IsActive = true },
                    new Category { Id = 3, Name = "Furniture", Slug = "furniture", Description = "Desks, chairs, shelves, dorm furniture", IsActive = true },
                    new Category { Id = 4, Name = "Clothing", Slug = "clothing", Description = "Apparel and campus merchandise", IsActive = true },
                    new Category { Id = 5, Name = "School Supplies", Slug = "school-supplies", Description = "Stationery, lab kits, art supplies", IsActive = true },
                    new Category { Id = 6, Name = "Other", Slug = "other", Description = "Everything else", IsActive = true });
            });

            modelBuilder.Entity<UserProfile>(entity =>
            {
                entity.HasIndex(u => u.Email).IsUnique();
            });

            modelBuilder.Entity<UserCredential>(entity =>
            {
                entity.HasIndex(c => c.Email).IsUnique();
                entity.HasIndex(c => c.UserId).IsUnique();
                entity.HasOne<UserProfile>().WithOne().HasForeignKey<UserCredential>(c => c.UserId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<RefreshSession>(entity =>
            {
                entity.HasIndex(s => s.TokenHash).IsUnique();
                entity.HasIndex(s => s.UserId);
            });

            modelBuilder.Entity<PasswordResetToken>(entity =>
            {
                entity.HasIndex(t => t.TokenHash).IsUnique();
            });

            modelBuilder.Entity<Listing>(entity =>
            {
                entity.Property(l => l.Price).HasPrecision(10, 2);
                entity.Property(l => l.Condition).HasConversion<string>().HasMaxLength(20);
                entity.HasIndex(l => l.SellerId);
                entity.HasIndex(l => l.CategoryId);
                entity.HasIndex(l => l.Campus);
                entity.HasIndex(l => l.Price);
                entity.HasQueryFilter(l => !l.IsDeleted);
                entity.HasOne<Category>().WithMany().HasForeignKey(l => l.CategoryId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne<UserProfile>().WithMany().HasForeignKey(l => l.SellerId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<ItemAvailability>(entity =>
            {
                entity.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);
                entity.HasIndex(a => a.SellerId);
            });

            modelBuilder.Entity<AvailabilityHistory>(entity =>
            {
                entity.Property(h => h.FromStatus).HasConversion<string>().HasMaxLength(20);
                entity.Property(h => h.ToStatus).HasConversion<string>().HasMaxLength(20);
                entity.HasIndex(h => h.ListingId);
            });

            modelBuilder.Entity<FilterOption>(entity =>
            {
                entity.Property(o => o.Type).HasConversion<string>().HasMaxLength(20);
                entity.HasIndex(o => new { o.Type, o.Value }).IsUnique();

                entity.HasData(
                    new FilterOption { Id = 1, Type = FilterOptionType.Condition, Value = "New", DisplayName = "New", SortOrder = 1, IsActive = true },
                    new FilterOption { Id = 2, Type = FilterOptionType.Condition, Value = "LikeNew", DisplayName = "Like New", SortOrder = 2, IsActive = true },
                    new FilterOption { Id = 3, Type = FilterOptionType.Condition, Value = "Good", DisplayName = "Good", SortOrder = 3, IsActive = true },
                    new FilterOption { Id = 4, Type = FilterOptionType.Condition, Value = "Fair", DisplayName = "Fair", SortOrder = 4, IsActive = true },
                    new FilterOption { Id = 5, Type = FilterOptionType.Condition, Value = "Poor", DisplayName = "Poor", SortOrder = 5, IsActive = true },
                    new FilterOption { Id = 6, Type = FilterOptionType.Campus, Value = "Downtown", DisplayName = "Downtown", SortOrder = 1, IsActive = true },
                    new FilterOption { Id = 7, Type = FilterOptionType.Campus, Value = "North", DisplayName = "North", SortOrder = 2, IsActive = true },
                    new FilterOption { Id = 8, Type = FilterOptionType.Campus, Value = "South", DisplayName = "South", SortOrder = 3, IsActive = true });
            });

            modelBuilder.Entity<PriceRangePreset>(entity =>
            {
                entity.Property(p => p.MinPrice).HasPrecision(10, 2);
                entity.Property(p => p.MaxPrice).HasPrecision(10, 2);

                entity.HasData(
                    new PriceRangePreset { Id = 1, Label = "Under $25", MinPrice = null, MaxPrice = 25m, SortOrder = 1 },
                    new PriceRangePreset { Id = 2, Label = "$25–$100", MinPrice = 25m, MaxPrice = 100m, SortOrder = 2 },
                    new PriceRangePreset { Id = 3, Label = "$100–$250", MinPrice = 100m, MaxPrice = 250m, SortOrder = 3 },
                    new PriceRangePreset { Id = 4, Label = "$250+", MinPrice = 250m, MaxPrice = null, SortOrder = 4 });
            });

            modelBuilder.Entity<MediaAsset>(entity =>
            {
                entity.HasIndex(m => m.ListingId);
            });

            modelBuilder.Entity<Conversation>(entity =>
            {
                entity.HasIndex(c => new { c.ListingId, c.BuyerId }).IsUnique();
                entity.HasIndex(c => c.SellerId);
                entity.HasMany(c => c.Messages)
                    .WithOne()
                    .HasForeignKey(m => m.ConversationId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<Message>(entity =>
            {
                entity.HasIndex(m => new { m.ConversationId, m.SentAt });
            });
        }
    }
}
