using CampusMarketplace.Api.DTOs;
using CampusMarketplace.Api.Exceptions;
using CampusMarketplace.Api.Models;
using CampusMarketplace.Api.Repositories;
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
            Validate(request);

            var item = await repository.GetById(listingId);
            if (item is null)
            {
                return null;
            }

            var history = new List<AvailabilityHistory>();
            AddIfNotNull(history, ExpireReservation(item));

            EnsureNotSold(item);
            if (item.Status == AvailabilityStatus.Reserved)
            {
                throw new ConflictException("Item is already reserved.");
            }

            if (request.BuyerId == item.SellerId)
            {
                throw new InvalidOperationException("Sellers cannot reserve their own item.");
            }

            history.Add(ChangeStatus(item, AvailabilityStatus.Reserved, request.BuyerId));
            item.ReservedByUserId = request.BuyerId;
            item.ReservedUntil = DateTime.UtcNow.AddHours(request.HoldHours);

            await Save(item, history);
            return item;
        }

        public async Task<ItemAvailability?> Release(Guid listingId, StatusChangeRequest request)
        {
            var item = await repository.GetById(listingId);
            if (item is null)
            {
                return null;
            }

            var history = new List<AvailabilityHistory>();
            AddIfNotNull(history, ExpireReservation(item));

            EnsureNotSold(item);
            if (item.Status != AvailabilityStatus.Reserved)
            {
                throw new ConflictException("Item is not reserved.");
            }

            if (request.ActingUserId != item.SellerId && request.ActingUserId != item.ReservedByUserId)
            {
                throw new ForbiddenException("Only the seller or the buyer who reserved the item can release it.");
            }

            history.Add(ChangeStatus(item, AvailabilityStatus.Available, request.ActingUserId));
            item.ReservedByUserId = null;
            item.ReservedUntil = null;

            await Save(item, history);
            return item;
        }

        public async Task<ItemAvailability?> Sell(Guid listingId, StatusChangeRequest request)
        {
            var item = await repository.GetById(listingId);
            if (item is null)
            {
                return null;
            }

            var history = new List<AvailabilityHistory>();
            AddIfNotNull(history, ExpireReservation(item));

            EnsureNotSold(item);
            if (request.ActingUserId != item.SellerId)
            {
                throw new ForbiddenException("Only the seller can mark the item as sold.");
            }

            // A sale from Reserved keeps ReservedByUserId as the record of who bought it.
            history.Add(ChangeStatus(item, AvailabilityStatus.Sold, request.ActingUserId));
            item.ReservedUntil = null;

            await Save(item, history);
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
            var expired = ExpireReservation(item);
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

        private static AvailabilityHistory? ExpireReservation(ItemAvailability item)
        {
            if (item.Status != AvailabilityStatus.Reserved || item.ReservedUntil is null || item.ReservedUntil >= DateTime.UtcNow)
            {
                return null;
            }

            var history = ChangeStatus(item, AvailabilityStatus.Available, null);
            item.ReservedByUserId = null;
            item.ReservedUntil = null;
            return history;
        }

        private static AvailabilityHistory ChangeStatus(ItemAvailability item, AvailabilityStatus toStatus, Guid? changedByUserId)
        {
            var now = DateTime.UtcNow;
            var history = new AvailabilityHistory
            {
                Id = Guid.NewGuid(),
                ListingId = item.ListingId,
                FromStatus = item.Status,
                ToStatus = toStatus,
                ChangedByUserId = changedByUserId,
                ChangedAt = now
            };

            item.Status = toStatus;
            item.UpdatedAt = now;
            return history;
        }

        private static void EnsureNotSold(ItemAvailability item)
        {
            if (item.Status == AvailabilityStatus.Sold)
            {
                throw new ConflictException("Item already sold.");
            }
        }

        private static void AddIfNotNull(List<AvailabilityHistory> history, AvailabilityHistory? entry)
        {
            if (entry is not null)
            {
                history.Add(entry);
            }
        }

        private static void Validate(ReserveRequest request)
        {
            if (request.BuyerId == Guid.Empty)
            {
                throw new InvalidOperationException("BuyerId is required.");
            }

            if (request.HoldHours < 1 || request.HoldHours > 72)
            {
                throw new InvalidOperationException("HoldHours must be between 1 and 72.");
            }
        }
    }
}
