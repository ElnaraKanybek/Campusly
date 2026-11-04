using CampusMarketplace.Api.Authorization;
using CampusMarketplace.Api.Contracts;
using CampusMarketplace.Data.Repositories;
using CampusMarketplace.Domain.Entities;
using CampusMarketplace.Domain.Services;

namespace CampusMarketplace.Api.Services
{
    public sealed class ListingService(
        IListingRepository repository,
        ICategoryService categoryService,
        IUserService userService,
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

            var sellerId = currentUser.UserId;
            if (await userService.GetById(sellerId) is null)
            {
                throw new InvalidOperationException("Create your profile before posting a listing.");
            }

            var now = DateTime.UtcNow;
            var listing = new Listing
            {
                Id = Guid.NewGuid(),
                Title = request.Title.Trim(),
                Description = request.Description?.Trim() ?? string.Empty,
                Price = request.Price,
                Condition = request.Condition,
                CategoryId = request.CategoryId,
                SellerId = sellerId,
                Campus = request.Campus.Trim(),
                CreatedAt = now,
                UpdatedAt = now
            };

            // A listing and its availability record are created together or not at all.
            return await unitOfWork.InTransaction(async () =>
            {
                await repository.Add(listing);
                await inventoryService.Create(new CreateAvailabilityRequest(listing.Id));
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
            var category = await categoryService.GetById(categoryId);
            if (category is not { IsActive: true })
            {
                throw new InvalidOperationException($"Category {categoryId} does not exist or is inactive.");
            }
        }
    }
}
