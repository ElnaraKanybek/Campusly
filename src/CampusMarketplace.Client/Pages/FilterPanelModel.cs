using CampusMarketplace.Client.Services;

namespace CampusMarketplace.Client.Pages
{
    // View model for the _FilterPanel partial. Options is null when the options request failed.
    public sealed record FilterPanelModel(FilterOptions? Options, FilterSelection Selection, IReadOnlyList<string> Errors, string RetryUrl);
}
