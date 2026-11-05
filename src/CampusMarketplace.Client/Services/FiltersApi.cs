namespace CampusMarketplace.Client.Services
{
    public sealed class FiltersApi(ApiClient api)
    {
        public Task<ApiResult<FilterOptions>> Options(CancellationToken cancellationToken = default)
        {
            return api.GetResult<FilterOptions>("api/filters/options", cancellationToken);
        }

        public Task<ApiResult<FilterValidation>> Validate(FilterCriteria criteria, CancellationToken cancellationToken = default)
        {
            return api.PostResult<FilterCriteria, FilterValidation>("api/filters/validate", criteria, cancellationToken);
        }
    }
}
