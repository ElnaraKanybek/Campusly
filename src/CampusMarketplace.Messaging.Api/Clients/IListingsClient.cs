using CampusMarketplace.Contracts.Listings;

namespace CampusMarketplace.Messaging.Api.Clients
{
    public interface IListingsClient
    {
        Task<ListingContractDto?> GetListing(Guid listingId, CancellationToken cancellationToken = default);
    }
}
