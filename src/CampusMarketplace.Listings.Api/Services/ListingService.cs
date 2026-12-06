using CampusMarketplace.Listings.Api.Authorization;
using CampusMarketplace.Listings.Api.Clients;
using CampusMarketplace.Listings.Api.Contracts;
using CampusMarketplace.Listings.Data.Repositories;
using CampusMarketplace.Listings.Domain.Entities;
using CampusMarketplace.Listings.Domain.Services;

namespace CampusMarketplace.Listings.Api.Services
{
    public sealed class ListingService(
        IListingRepository repository,
        ICatalogClient catalogClient,
        IInventoryService inventoryService,
        IUnitOfWork unitOfWork,
        ICurrentUser currentUser) : IListingService
    {
        public Task<List<Listing>> GetAll(Guid? sellerId, int? categoryId, string? campus)
        {
            return repository.GetAll(sellerId, categoryId, campus);
        }

        public Task<Listing?> GetById(Guid id)
        {
            return repository.GetById(id);
        }

        public async Task<Listing> Create(CreateListingRequest request)
        {
            ListingRules.Validate(request.Title, request.Description, request.Price, request.Condition, request.Campus);

            await EnsureCategoryIsActive(request.CategoryId);

            // The seller is the signed-in user's own profile; a caller without one gets a 404 telling them to create it.
            var seller = await catalogClient.RequireCurrentUser();

            var now = DateTime.UtcNow;
            var listing = new Listing
            {
                Id = Guid.NewGuid(),
                Title = request.Title.Trim(),
                Description = request.Description?.Trim() ?? string.Empty,
                Price = request.Price,
                Condition = request.Condition,
                CategoryId = request.CategoryId,
                SellerId = seller.Id,
                Campus = request.Campus.Trim(),
                CreatedAt = now,
                UpdatedAt = now
            };

            // A listing and its availability record are created together or not at all.
            return await unitOfWork.InTransaction(async () =>
            {
                await repository.Add(listing);
                await inventoryService.CreateForListing(listing.Id, listing.SellerId);
                return listing;
            });
        }

        public async Task<Listing?> Update(Guid id, UpdateListingRequest request)
        {
            ListingRules.Validate(request.Title, request.Description, request.Price, request.Condition, request.Campus);

            var listing = await repository.GetById(id);
            if (listing is null)
            {
                return null;
            }

            ListingRules.EnsureSeller(listing, currentUser.UserId);
            ListingRules.EnsureEditable(await inventoryService.GetById(id));

            if (request.CategoryId != listing.CategoryId)
            {
                await EnsureCategoryIsActive(request.CategoryId);
            }

            listing.Title = request.Title.Trim();
            listing.Description = request.Description?.Trim() ?? string.Empty;
            listing.Price = request.Price;
            listing.Condition = request.Condition;
            listing.CategoryId = request.CategoryId;
            listing.Campus = request.Campus.Trim();
            listing.UpdatedAt = DateTime.UtcNow;

            await repository.Update(listing);
            return listing;
        }

        public async Task<bool> Delete(Guid id)
        {
            var listing = await repository.GetById(id);
            if (listing is null)
            {
                return false;
            }

            ListingRules.EnsureSeller(listing, currentUser.UserId);

            return await unitOfWork.InTransaction(async () =>
            {
                listing.IsDeleted = true;
                listing.UpdatedAt = DateTime.UtcNow;
                await repository.Update(listing);
                await inventoryService.Delete(id);
                return true;
            });
        }

        private async Task EnsureCategoryIsActive(int categoryId)
        {
            var category = await catalogClient.GetCategory(categoryId);
            if (category is not { IsActive: true })
            {
                throw new InvalidOperationException($"Category {categoryId} does not exist or is inactive.");
            }
        }
    }
}
