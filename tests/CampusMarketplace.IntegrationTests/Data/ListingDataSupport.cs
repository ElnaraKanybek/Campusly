using CampusMarketplace.Data.Context;
using CampusMarketplace.Domain.Entities;
using CampusMarketplace.Domain.Enums;
using CampusMarketplace.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace CampusMarketplace.IntegrationTests.Data
{
    // Builds rows straight in the database so the data-layer tests do not depend on the HTTP pipeline.
    public static class ListingDataSupport
    {
        public static async Task<Guid> AddUser(CampusApiFactory factory, string? email = null)
        {
            using var scope = factory.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<CampusMarketplaceDbContext>();
            var id = Guid.NewGuid();
            var now = DateTime.UtcNow;
            context.Users.Add(new UserProfile
            {
                Id = id,
                Email = email ?? $"{id:N}@example.edu",
                FirstName = "Test",
                LastName = "Seller",
                Campus = "Downtown",
                CreatedAt = now,
                UpdatedAt = now
            });
            await context.SaveChangesAsync();
            return id;
        }

        public static Listing NewListing(Guid sellerId, int categoryId = 1, string campus = "Downtown", decimal price = 60m, string title = "TI-84 Plus calculator", DateTime? createdAt = null)
        {
            var now = createdAt ?? DateTime.UtcNow;
            return new Listing
            {
                Id = Guid.NewGuid(),
                Title = title,
                Description = "Works perfectly, new batteries.",
                Price = price,
                Condition = ItemCondition.Good,
                CategoryId = categoryId,
                SellerId = sellerId,
                Campus = campus,
                CreatedAt = now,
                UpdatedAt = now
            };
        }
    }
}
