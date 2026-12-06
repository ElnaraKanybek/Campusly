using CampusMarketplace.Listings.Domain.Enums;

namespace CampusMarketplace.Listings.Domain.Entities
{
    public class SearchQuery
    {
        public List<string> Terms { get; set; } = [];

        public decimal? MinPrice { get; set; }

        public decimal? MaxPrice { get; set; }

        public ItemCondition? Condition { get; set; }

        public int? CategoryId { get; set; }

        public string? Campus { get; set; }

        public string Sort { get; set; } = "newest";

        public int Page { get; set; } = 1;

        public int PageSize { get; set; } = 20;
    }
}
