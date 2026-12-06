using CampusMarketplace.Listings.Domain.Entities;
using CampusMarketplace.Listings.Domain.Enums;
using CampusMarketplace.Listings.Domain.Exceptions;

namespace CampusMarketplace.Listings.Domain.Services
{
    // The availability state machine. Each transition mutates the item and returns the history rows to persist.
    public static class AvailabilityRules
    {
        public const int MinHoldHours = 1;
        public const int MaxHoldHours = 72;

        public static void ValidateReservation(Guid buyerId, int holdHours)
        {
            if (buyerId == Guid.Empty)
            {
                throw new InvalidOperationException("BuyerId is required.");
            }

            if (holdHours < MinHoldHours || holdHours > MaxHoldHours)
            {
                throw new InvalidOperationException($"HoldHours must be between {MinHoldHours} and {MaxHoldHours}.");
            }
        }

        public static void EnsureSeller(ItemAvailability item, Guid actingUserId)
        {
            if (actingUserId == Guid.Empty || item.SellerId != actingUserId)
            {
                throw new ForbiddenException("Only the seller can perform this action.");
            }
        }

        public static void EnsureSellerOrBuyer(ItemAvailability item, Guid actingUserId)
        {
            if (actingUserId == Guid.Empty || (item.SellerId != actingUserId && item.ReservedByUserId != actingUserId))
            {
                throw new ForbiddenException("Only the seller or the buyer who reserved the item can perform this action.");
            }
        }

        public static List<AvailabilityHistory> Reserve(ItemAvailability item, Guid buyerId, int holdHours, DateTime now)
        {
            ValidateReservation(buyerId, holdHours);

            var history = StartTransition(item, now);

            if (item.Status == AvailabilityStatus.Reserved)
            {
                throw new ConflictException("Item is already reserved.");
            }

            if (buyerId == item.SellerId)
            {
                throw new InvalidOperationException("Sellers cannot reserve their own item.");
            }

            history.Add(ChangeStatus(item, AvailabilityStatus.Reserved, buyerId, now));
            item.ReservedByUserId = buyerId;
            item.ReservedUntil = now.AddHours(holdHours);
            return history;
        }

        public static List<AvailabilityHistory> Release(ItemAvailability item, Guid actingUserId, DateTime now)
        {
            var history = StartTransition(item, now);

            if (item.Status != AvailabilityStatus.Reserved)
            {
                throw new ConflictException("Item is not reserved.");
            }

            EnsureSellerOrBuyer(item, actingUserId);

            history.Add(ChangeStatus(item, AvailabilityStatus.Available, actingUserId, now));
            item.ReservedByUserId = null;
            item.ReservedUntil = null;
            return history;
        }

        public static List<AvailabilityHistory> Sell(ItemAvailability item, Guid actingUserId, DateTime now)
        {
            var history = StartTransition(item, now);

            EnsureSeller(item, actingUserId);

            // A sale from Reserved keeps ReservedByUserId as the record of who bought it.
            history.Add(ChangeStatus(item, AvailabilityStatus.Sold, actingUserId, now));
            item.ReservedUntil = null;
            return history;
        }

        public static AvailabilityHistory? ExpireReservation(ItemAvailability item, DateTime now)
        {
            if (item.Status != AvailabilityStatus.Reserved || item.ReservedUntil is null || item.ReservedUntil >= now)
            {
                return null;
            }

            var history = ChangeStatus(item, AvailabilityStatus.Available, null, now);
            item.ReservedByUserId = null;
            item.ReservedUntil = null;
            return history;
        }

        // A lapsed hold is released before any transition, and nothing may follow a sale.
        private static List<AvailabilityHistory> StartTransition(ItemAvailability item, DateTime now)
        {
            var history = new List<AvailabilityHistory>();
            var expired = ExpireReservation(item, now);
            if (expired is not null)
            {
                history.Add(expired);
            }

            if (item.Status == AvailabilityStatus.Sold)
            {
                throw new ConflictException("Item already sold.");
            }

            return history;
        }

        private static AvailabilityHistory ChangeStatus(ItemAvailability item, AvailabilityStatus toStatus, Guid? changedByUserId, DateTime now)
        {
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
    }
}
