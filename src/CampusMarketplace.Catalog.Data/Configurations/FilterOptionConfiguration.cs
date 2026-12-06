using CampusMarketplace.Catalog.Domain.Entities;
using CampusMarketplace.Catalog.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusMarketplace.Catalog.Data.Configurations
{
    public sealed class FilterOptionConfiguration : IEntityTypeConfiguration<FilterOption>
    {
        public void Configure(EntityTypeBuilder<FilterOption> builder)
        {
            builder.Property(o => o.Type).HasConversion<string>().HasMaxLength(20);
            builder.HasIndex(o => new { o.Type, o.Value }).IsUnique();

            builder.HasData(
                new FilterOption { Id = 1, Type = FilterOptionType.Condition, Value = "New", DisplayName = "New", SortOrder = 1, IsActive = true },
                new FilterOption { Id = 2, Type = FilterOptionType.Condition, Value = "LikeNew", DisplayName = "Like New", SortOrder = 2, IsActive = true },
                new FilterOption { Id = 3, Type = FilterOptionType.Condition, Value = "Good", DisplayName = "Good", SortOrder = 3, IsActive = true },
                new FilterOption { Id = 4, Type = FilterOptionType.Condition, Value = "Fair", DisplayName = "Fair", SortOrder = 4, IsActive = true },
                new FilterOption { Id = 5, Type = FilterOptionType.Condition, Value = "Poor", DisplayName = "Poor", SortOrder = 5, IsActive = true },
                new FilterOption { Id = 6, Type = FilterOptionType.Campus, Value = "Downtown", DisplayName = "Downtown", SortOrder = 1, IsActive = true },
                new FilterOption { Id = 7, Type = FilterOptionType.Campus, Value = "North", DisplayName = "North", SortOrder = 2, IsActive = true },
                new FilterOption { Id = 8, Type = FilterOptionType.Campus, Value = "South", DisplayName = "South", SortOrder = 3, IsActive = true });
        }
    }
}
