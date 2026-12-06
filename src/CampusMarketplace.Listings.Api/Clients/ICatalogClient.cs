using CampusMarketplace.Contracts.Catalog;

namespace CampusMarketplace.Listings.Api.Clients
{
    public interface ICatalogClient
    {
        Task<CategoryContractDto?> GetCategory(int categoryId, CancellationToken cancellationToken = default);

        Task<UserContractDto> RequireCurrentUser(CancellationToken cancellationToken = default);

        Task<FilterValidationResultDto> ValidateFilters(FilterValidationRequestDto request, CancellationToken cancellationToken = default);
    }
}
