using CampusMarketplace.Client.Services;

namespace CampusMarketplace.Client.Pages
{
    // The labels come from the filter options, so the card shows "Like New" and "Books", not API codes.
    public sealed record ResultCardModel(SearchResultItem Item, string ConditionLabel, string? CategoryName);
}
