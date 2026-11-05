using CampusMarketplace.Data.Context;
using CampusMarketplace.Data.Repositories;
using CampusMarketplace.Domain.Entities;
using CampusMarketplace.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;

namespace CampusMarketplace.IntegrationTests.Data
{
    // The Listings table as EF sees it: these fail if someone edits ListingConfiguration or the entity.
    [Collection(ApiCollection.Name)]
    public sealed class ListingModelTests(CampusApiFactory factory)
    {
        private IEntityType ListingType()
        {
            using var scope = factory.Services.CreateScope();
            return scope.ServiceProvider.GetRequiredService<CampusMarketplaceDbContext>().Model.FindEntityType(typeof(Listing))!;
        }

        [Fact]
        public void Price_IsDecimalTenCommaTwo()
        {
            var price = ListingType().FindProperty(nameof(Listing.Price))!;

            Assert.Equal(10, price.GetPrecision());
            Assert.Equal(2, price.GetScale());
        }

        [Fact]
        public void Condition_IsStoredAsAStringOfAtMostTwentyCharacters()
        {
            var condition = ListingType().FindProperty(nameof(Listing.Condition))!;

            Assert.Equal(typeof(string), condition.GetProviderClrType() ?? condition.ClrType);
            Assert.Equal(20, condition.GetMaxLength());
        }

        [Theory]
        [InlineData(nameof(Listing.SellerId))]
        [InlineData(nameof(Listing.CategoryId))]
        [InlineData(nameof(Listing.Campus))]
        [InlineData(nameof(Listing.Price))]
        public void Column_HasANonUniqueIndex(string property)
        {
            var index = Assert.Single(ListingType().GetIndexes(), i => i.Properties.Count == 1 && i.Properties[0].Name == property);

            Assert.False(index.IsUnique);
        }

        [Fact]
        public void ForeignKeys_ToCategoriesAndUsers_AreRestrict()
        {
            var foreignKeys = ListingType().GetForeignKeys().ToList();

            Assert.Equal(2, foreignKeys.Count);
            Assert.Contains(foreignKeys, fk => fk.PrincipalEntityType.ClrType == typeof(Category) && fk.DeleteBehavior == DeleteBehavior.Restrict);
            Assert.Contains(foreignKeys, fk => fk.PrincipalEntityType.ClrType == typeof(UserProfile) && fk.DeleteBehavior == DeleteBehavior.Restrict);
        }

        [Fact]
        public void NoOtherTable_HasAHardForeignKeyToListings()
        {
            using var scope = factory.Services.CreateScope();
            var model = scope.ServiceProvider.GetRequiredService<CampusMarketplaceDbContext>().Model;

            var pointingAtListings = model.GetEntityTypes()
                .SelectMany(entity => entity.GetForeignKeys())
                .Where(fk => fk.PrincipalEntityType.ClrType == typeof(Listing))
                .Select(fk => fk.DeclaringEntityType.ClrType.Name)
                .ToList();

            Assert.Empty(pointingAtListings);
        }

        [Fact]
        public void IsDeleted_BacksASoftDeleteQueryFilter()
        {
            using var scope = factory.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<CampusMarketplaceDbContext>();

            var filtered = context.Listings.ToQueryString();
            var unfiltered = context.Listings.IgnoreQueryFilters().ToQueryString();

            Assert.Contains("WHERE [l].[IsDeleted]", filtered);
            Assert.DoesNotContain("WHERE", unfiltered);
        }

        [Fact]
        public void DataProject_ReferencesDomainButNeverApi()
        {
            var referenced = typeof(IListingRepository).Assembly.GetReferencedAssemblies().Select(name => name.Name).ToList();

            Assert.Contains("CampusMarketplace.Domain", referenced);
            Assert.DoesNotContain("CampusMarketplace.Api", referenced);
        }
    }
}
