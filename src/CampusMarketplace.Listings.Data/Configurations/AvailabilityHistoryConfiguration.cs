using CampusMarketplace.Listings.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusMarketplace.Listings.Data.Configurations
{
    public sealed class AvailabilityHistoryConfiguration : IEntityTypeConfiguration<AvailabilityHistory>
    {
        public void Configure(EntityTypeBuilder<AvailabilityHistory> builder)
        {
            builder.Property(h => h.FromStatus).HasConversion<string>().HasMaxLength(20);
            builder.Property(h => h.ToStatus).HasConversion<string>().HasMaxLength(20);
            builder.HasIndex(h => h.ListingId);
        }
    }
}
