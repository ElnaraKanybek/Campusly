using CampusMarketplace.Listings.Api.Authorization;
using CampusMarketplace.Listings.Api.Contracts;
using CampusMarketplace.Listings.Data.Repositories;
using CampusMarketplace.Listings.Domain.Entities;
using CampusMarketplace.Listings.Domain.Enums;
using CampusMarketplace.Listings.Domain.Exceptions;
using CampusMarketplace.Listings.Domain.Services;
using Microsoft.EntityFrameworkCore;

namespace CampusMarketplace.Listings.Api.Services
{
    public sealed class InventoryService(IInventoryRepository repository, ICurrentUser currentUser) : IInventoryService
    {
        private const int MaxBatchSize = 100;

        public async Task<ItemAvailability?> GetById(Guid listingId)
        {
            var item = await repository.GetById(listingId);
            if (item is null)
            {
                return null;
            }

            await ApplyExpiry(item);
            return item;
        }

        public async Task<List<ItemAvailability>> GetBatch(BatchAvailabilityRequest request)
        {
            if (request.ListingIds is null || request.ListingIds.Count == 0)
            {
                throw new InvalidOperationException("ListingIds must contain at least one id.");
            }

            if (request.ListingIds.Count > MaxBatchSize)
            {
                throw new InvalidOperationException($"A batch can contain at most {MaxBatchSize} listing ids.");
            }

            var items = await repository.GetByIds(request.ListingIds.Distinct().ToList());
            foreach (var item in items)
            {
                await ApplyExpiry(item);
            }

            return items;
        }

        public async Task<List<AvailabilityHistory>?> History(Guid listingId)
        {
            var item = await repository.GetById(listingId);
            if (item is null)
            {
                return null;
            }

            // Release a lapsed hold first so its release shows up in the history being read.
            await ApplyExpiry(item);
            return await repository.GetHistory(listingId);
        }

        public Task<ItemAvailability> Create(CreateAvailabilityRequest request)
        {
            return CreateForListing(request.ListingId, currentUser.UserId);
        }

        // Listings passes the listing's own seller, so the availability row never depends on who the HTTP caller is.
        public async Task<ItemAvailability> CreateForListing(Guid listingId, Guid sellerId)
        {
            if (listingId == Guid.Empty)
            {
                throw new InvalidOperationException("ListingId is required.");
            }

            if (await repository.GetById(listingId) is not null)
            {
                throw new ConflictException($"Availability for listing {listingId} already exists.");
            }

            var now = DateTime.UtcNow;
            var item = new ItemAvailability
            {
                ListingId = listingId,
                Status = AvailabilityStatus.Available,
                SellerId = sellerId,
                CreatedAt = now,
                UpdatedAt = now
            };

            await repository.Add(item, null);
            return item;
        }

        public async Task<ItemAvailability?> Reserve(Guid listingId, ReserveRequest request)
        {
            var buyerId = currentUser.UserId;
            AvailabilityRules.ValidateReservation(buyerId, request.HoldHours);

            var item = await repository.GetById(listingId);
            if (item is null)
            {
                return null;
            }

            await Save(item, AvailabilityRules.Reserve(item, buyerId, request.HoldHours, DateTime.UtcNow));
            return item;
        }

        public async Task<ItemAvailability?> Release(Guid listingId)
        {
            var item = await repository.GetById(listingId);
            if (item is null)
            {
                return null;
            }

            await Save(item, AvailabilityRules.Release(item, currentUser.UserId, DateTime.UtcNow));
            return item;
        }

        public async Task<ItemAvailability?> Sell(Guid listingId)
        {
            var item = await repository.GetById(listingId);
            if (item is null)
            {
                return null;
            }

            await Save(item, AvailabilityRules.Sell(item, currentUser.UserId, DateTime.UtcNow));
            return item;
        }

        public async Task<bool> Delete(Guid listingId)
        {
            var item = await repository.GetById(listingId);
            if (item is null)
            {
                return false;
            }

            await repository.Delete(item);
            return true;
        }

        private async Task ApplyExpiry(ItemAvailability item)
        {
            var expired = AvailabilityRules.ExpireReservation(item, DateTime.UtcNow);
            if (expired is null)
            {
                return;
            }

            try
            {
                await repository.Update(item, [expired]);
            }
            catch (DbUpdateConcurrencyException)
            {
                // Another request changed the row first; return its version instead.
                await repository.Reload(item);
            }
        }

        private async Task Save(ItemAvailability item, List<AvailabilityHistory> history)
        {
            try
            {
                await repository.Update(item, history);
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new ConflictException("The item was changed by another request. Please retry.");
            }
        }
    }
}
