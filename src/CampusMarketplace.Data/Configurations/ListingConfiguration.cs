using CampusMarketplace.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusMarketplace.Data.Configurations
{
    public sealed class ListingConfiguration : IEntityTypeConfiguration<Listing>
    {
        public void Configure(EntityTypeBuilder<Listing> builder)
        {
            builder.Property(l => l.Price).HasPrecision(10, 2);
            builder.Property(l => l.Condition).HasConversion<string>().HasMaxLength(20);
            builder.HasIndex(l => l.SellerId);
            builder.HasIndex(l => l.CategoryId);
            builder.HasIndex(l => l.Campus);
            builder.HasIndex(l => l.Price);
            builder.HasQueryFilter(l => !l.IsDeleted);
            builder.HasOne<Category>().WithMany().HasForeignKey(l => l.CategoryId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne<UserProfile>().WithMany().HasForeignKey(l => l.SellerId).OnDelete(DeleteBehavior.Restrict);
        }
    }
}
