namespace CampusMarketplace.Client.Services
{
    public sealed class SearchApi(ApiClient api)
    {
        public Task<ApiResult<PagedResult<SearchResultItem>>> Search(SearchQuery query, FilterCriteria criteria, CancellationToken cancellationToken = default)
        {
            return api.GetResult<PagedResult<SearchResultItem>>(query.ToApiPath(criteria), cancellationToken);
        }
    }
}
