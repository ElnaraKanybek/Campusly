using CampusMarketplace.Listings.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusMarketplace.Listings.Data.Configurations
{
    public sealed class ItemAvailabilityConfiguration : IEntityTypeConfiguration<ItemAvailability>
    {
        public void Configure(EntityTypeBuilder<ItemAvailability> builder)
        {
            builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);
            builder.HasIndex(a => a.SellerId);
        }
    }
}
