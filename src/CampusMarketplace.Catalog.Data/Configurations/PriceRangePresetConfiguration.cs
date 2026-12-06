using CampusMarketplace.Catalog.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusMarketplace.Catalog.Data.Configurations
{
    public sealed class PriceRangePresetConfiguration : IEntityTypeConfiguration<PriceRangePreset>
    {
        public void Configure(EntityTypeBuilder<PriceRangePreset> builder)
        {
            builder.Property(p => p.MinPrice).HasPrecision(10, 2);
            builder.Property(p => p.MaxPrice).HasPrecision(10, 2);

            builder.HasData(
                new PriceRangePreset { Id = 1, Label = "Under $25", MinPrice = null, MaxPrice = 25m, SortOrder = 1 },
                new PriceRangePreset { Id = 2, Label = "$25–$100", MinPrice = 25m, MaxPrice = 100m, SortOrder = 2 },
                new PriceRangePreset { Id = 3, Label = "$100–$250", MinPrice = 100m, MaxPrice = 250m, SortOrder = 3 },
                new PriceRangePreset { Id = 4, Label = "$250+", MinPrice = 250m, MaxPrice = null, SortOrder = 4 });
        }
    }
}
