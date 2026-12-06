using CampusMarketplace.Catalog.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CampusMarketplace.Catalog.Data.Configurations
{
    public sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
    {
        public void Configure(EntityTypeBuilder<Category> builder)
        {
            builder.HasIndex(c => c.Name).IsUnique();
            builder.HasIndex(c => c.Slug).IsUnique();

            builder.HasData(
                new Category { Id = 1, Name = "Books", Slug = "books", Description = "Textbooks, novels, and study guides", IsActive = true },
                new Category { Id = 2, Name = "Electronics", Slug = "electronics", Description = "Laptops, phones, calculators, accessories", IsActive = true },
                new Category { Id = 3, Name = "Furniture", Slug = "furniture", Description = "Desks, chairs, shelves, dorm furniture", IsActive = true },
                new Category { Id = 4, Name = "Clothing", Slug = "clothing", Description = "Apparel and campus merchandise", IsActive = true },
                new Category { Id = 5, Name = "School Supplies", Slug = "school-supplies", Description = "Stationery, lab kits, art supplies", IsActive = true },
                new Category { Id = 6, Name = "Other", Slug = "other", Description = "Everything else", IsActive = true });
        }
    }
}
