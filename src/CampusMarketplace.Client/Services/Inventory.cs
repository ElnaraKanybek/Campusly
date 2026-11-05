using System.Net;
using System.Text.Json.Serialization;

namespace CampusMarketplace.Client.Services
{
    // Mirrors the published AvailabilityStatus values; the API sends them as text.
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum AvailabilityStatus
    {
        Available,
        Reserved,
        Sold
    }

    // Client-side copies of the published DTOs (GET /api/inventory/{id} and /history). The client references no server project.
    public sealed record AvailabilityView(Guid ListingId, AvailabilityStatus Status, Guid SellerId, Guid? ReservedByUserId, DateTime? ReservedUntil, DateTime UpdatedAt);

    public sealed record AvailabilityHistoryEntry(AvailabilityStatus FromStatus, AvailabilityStatus ToStatus, Guid? ChangedByUserId, DateTime ChangedAt);

    // The body of a reserve request. It carries the hold length only: the API takes the buyer from the token.
    public sealed record ReserveBody(int HoldHours);

    public enum InventoryOutcome
    {
        Done,
        AlreadyReserved,   // 409: someone else got there first, or the state changed under the caller
        NoAccess,          // 403
        NotFound,          // 404
        Invalid,           // 400, for example a hold outside 1-72 hours
        Failed             // anything else
    }

    public static class InventoryOutcomes
    {
        public static InventoryOutcome From(HttpStatusCode status)
        {
            return status switch
            {
                HttpStatusCode.OK => InventoryOutcome.Done,
                HttpStatusCode.Conflict => InventoryOutcome.AlreadyReserved,
                HttpStatusCode.Forbidden => InventoryOutcome.NoAccess,
                HttpStatusCode.NotFound => InventoryOutcome.NotFound,
                HttpStatusCode.BadRequest => InventoryOutcome.Invalid,
                _ => InventoryOutcome.Failed
            };
        }
    }

    // What the signed-in (or anonymous) caller may do with an item right now. Buttons come from here, and the API still enforces the same rules.
    public sealed record AvailabilityActions(bool CanReserve, bool CanCancelHold, bool CanRelease, bool CanSell, bool SignInToReserve)
    {
        public const int MinHoldHours = 1;
        public const int MaxHoldHours = 72;

        public static readonly AvailabilityActions None = new(false, false, false, false, false);

        // A hold whose time has passed no longer blocks anyone: the API frees it on the next change.
        public static AvailabilityStatus EffectiveStatus(AvailabilityView item, DateTime utcNow)
        {
            return item.Status == AvailabilityStatus.Reserved && item.ReservedUntil is { } until && until <= utcNow
                ? AvailabilityStatus.Available
                : item.Status;
        }

        public static AvailabilityActions For(AvailabilityView item, Guid? currentUserId, DateTime utcNow)
        {
            var status = EffectiveStatus(item, utcNow);
            if (status == AvailabilityStatus.Sold)
            {
                return None;
            }

            if (currentUserId is null)
            {
                return status == AvailabilityStatus.Available ? None with { SignInToReserve = true } : None;
            }

            var me = currentUserId.Value;
            if (me == item.SellerId)
            {
                return new AvailabilityActions(false, false, CanRelease: status == AvailabilityStatus.Reserved, CanSell: true, false);
            }

            if (status == AvailabilityStatus.Available)
            {
                return None with { CanReserve = true };
            }

            return item.ReservedByUserId == me ? None with { CanCancelHold = true } : None;
        }
    }

    // Time left on a hold, as a short phrase.
    public static class HoldCountdown
    {
        public static string Format(DateTime until, DateTime utcNow)
        {
            var left = until - utcNow;
            if (left <= TimeSpan.Zero)
            {
                return "hold has ended";
            }

            if (left.TotalHours >= 1)
            {
                return $"{(int)left.TotalHours}h {left.Minutes}m left";
            }

            return left.TotalMinutes >= 1 ? $"{(int)left.TotalMinutes}m left" : "less than a minute left";
        }
    }

    // The availability endpoints, as the listing page uses them.
    public sealed class InventoryClient(ApiClient api)
    {
        public async Task<AvailabilityView?> Get(Guid listingId, CancellationToken cancellationToken = default)
        {
            return (await api.GetWithStatus<AvailabilityView>($"api/inventory/{listingId}", cancellationToken)).Value;
        }

        public async Task<IReadOnlyList<AvailabilityHistoryEntry>> History(Guid listingId, CancellationToken cancellationToken = default)
        {
            var result = await api.GetWithStatus<List<AvailabilityHistoryEntry>>($"api/inventory/{listingId}/history", cancellationToken);
            return result.Value ?? [];
        }

        public async Task<InventoryOutcome> Reserve(Guid listingId, int holdHours, CancellationToken cancellationToken = default)
        {
            var result = await api.PostWithStatus<ReserveBody, AvailabilityView>($"api/inventory/{listingId}/reserve", new ReserveBody(holdHours), cancellationToken);
            return InventoryOutcomes.From(result.Status);
        }

        public async Task<InventoryOutcome> Release(Guid listingId, CancellationToken cancellationToken = default)
        {
            var result = await api.PostWithStatus<AvailabilityView>($"api/inventory/{listingId}/release", cancellationToken);
            return InventoryOutcomes.From(result.Status);
        }

        public async Task<InventoryOutcome> Sell(Guid listingId, CancellationToken cancellationToken = default)
        {
            var result = await api.PostWithStatus<AvailabilityView>($"api/inventory/{listingId}/sell", cancellationToken);
            return InventoryOutcomes.From(result.Status);
        }
    }
}
