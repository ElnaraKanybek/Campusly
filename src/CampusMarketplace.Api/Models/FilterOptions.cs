namespace CampusMarketplace.Api.Models
{
    public class FilterOptions
    {
        public List<FilterOption> Conditions { get; set; } = [];

        public List<FilterOption> Campuses { get; set; } = [];

        public List<PriceRangePreset> PriceRanges { get; set; } = [];

        public List<Category> Categories { get; set; } = [];
    }
}
