using CampusMarketplace.Contracts.Catalog;

namespace CampusMarketplace.Messaging.Api.Clients
{
    public interface ICatalogClient
    {
        Task<UserSummaryContractDto?> GetUser(Guid userId, CancellationToken cancellationToken = default);
    }
}
