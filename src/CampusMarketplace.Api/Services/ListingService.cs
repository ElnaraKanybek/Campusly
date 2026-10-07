using CampusMarketplace.Api.DTOs;
using CampusMarketplace.Api.Exceptions;
using CampusMarketplace.Api.Models;
using CampusMarketplace.Api.Repositories;

namespace CampusMarketplace.Api.Services
{
    public sealed class ListingService(
        IListingRepository repository,
        ICategoryService categoryService,
        IUserService userService,
        IInventoryService inventoryService,
        IUnitOfWork unitOfWork) : IListingService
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
            Validate(request.Title, request.Description, request.Price, request.Condition, request.Campus);

            await EnsureCategoryIsActive(request.CategoryId);

            if (request.SellerId == Guid.Empty || await userService.GetById(request.SellerId) is null)
            {
                throw new InvalidOperationException($"Seller {request.SellerId} does not exist.");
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
                SellerId = request.SellerId,
                Campus = request.Campus.Trim(),
                CreatedAt = now,
                UpdatedAt = now
            };

            // A listing and its availability record are created together or not at all.
            return await unitOfWork.InTransaction(async () =>
            {
                await repository.Add(listing);
                await inventoryService.Create(new CreateAvailabilityRequest(listing.Id, listing.SellerId));
                return listing;
            });
        }

        public async Task<Listing?> Update(Guid id, UpdateListingRequest request)
        {
            Validate(request.Title, request.Description, request.Price, request.Condition, request.Campus);

            var listing = await repository.GetById(id);
            if (listing is null)
            {
                return null;
            }

            // Editing after a sale would rewrite the record of what was sold.
            var availability = await inventoryService.GetById(id);
            if (availability is { Status: AvailabilityStatus.Sold })
            {
                throw new ConflictException("This listing has been sold and can no longer be edited.");
            }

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

        private static void Validate(string title, string? description, decimal price, ItemCondition condition, string campus)
        {
            if (string.IsNullOrWhiteSpace(title) || title.Trim().Length < 3 || title.Trim().Length > 100)
            {
                throw new InvalidOperationException("Title must be between 3 and 100 characters.");
            }

            if (description is not null && description.Trim().Length > 1000)
            {
                throw new InvalidOperationException("Description cannot exceed 1000 characters.");
            }

            if (price < 0 || price > 100000)
            {
                throw new InvalidOperationException("Price must be between 0 and 100000.");
            }

            if (!Enum.IsDefined(condition))
            {
                throw new InvalidOperationException("Condition is not valid.");
            }

            if (string.IsNullOrWhiteSpace(campus) || campus.Trim().Length > 50)
            {
                throw new InvalidOperationException("Campus is required and cannot exceed 50 characters.");
            }
        }
    }
}
