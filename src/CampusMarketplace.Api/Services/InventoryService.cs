using CampusMarketplace.Api.Contracts;
using CampusMarketplace.Data.Repositories;
using CampusMarketplace.Domain.Entities;
using CampusMarketplace.Domain.Enums;
using CampusMarketplace.Domain.Exceptions;
using CampusMarketplace.Domain.Services;
using Microsoft.EntityFrameworkCore;

namespace CampusMarketplace.Api.Services
{
    public sealed class InventoryService(IInventoryRepository repository) : IInventoryService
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
            if (request.ListingIds is null)
            {
                throw new InvalidOperationException("ListingIds is required.");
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
            if (await repository.GetById(listingId) is null)
            {
                return null;
            }

            return await repository.GetHistory(listingId);
        }

        public async Task<ItemAvailability> Create(CreateAvailabilityRequest request)
        {
            if (request.ListingId == Guid.Empty)
            {
                throw new InvalidOperationException("ListingId is required.");
            }

            if (request.SellerId == Guid.Empty)
            {
                throw new InvalidOperationException("SellerId is required.");
            }

            if (await repository.GetById(request.ListingId) is not null)
            {
                throw new ConflictException($"Availability for listing {request.ListingId} already exists.");
            }

            var now = DateTime.UtcNow;
            var item = new ItemAvailability
            {
                ListingId = request.ListingId,
                Status = AvailabilityStatus.Available,
                SellerId = request.SellerId,
                CreatedAt = now,
                UpdatedAt = now
            };

            await repository.Add(item, null);
            return item;
        }

        public async Task<ItemAvailability?> Reserve(Guid listingId, ReserveRequest request)
        {
            AvailabilityRules.ValidateReservation(request.BuyerId, request.HoldHours);

            var item = await repository.GetById(listingId);
            if (item is null)
            {
                return null;
            }

            await Save(item, AvailabilityRules.Reserve(item, request.BuyerId, request.HoldHours, DateTime.UtcNow));
            return item;
        }

        public async Task<ItemAvailability?> Release(Guid listingId, StatusChangeRequest request)
        {
            var item = await repository.GetById(listingId);
            if (item is null)
            {
                return null;
            }

            await Save(item, AvailabilityRules.Release(item, request.ActingUserId, DateTime.UtcNow));
            return item;
        }

        public async Task<ItemAvailability?> Sell(Guid listingId, StatusChangeRequest request)
        {
            var item = await repository.GetById(listingId);
            if (item is null)
            {
                return null;
            }

            await Save(item, AvailabilityRules.Sell(item, request.ActingUserId, DateTime.UtcNow));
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
