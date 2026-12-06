namespace CampusMarketplace.Catalog.Domain.Entities
{
    public class FilterValidationResult
    {
        public bool IsValid => Errors.Count == 0;

        public List<string> Errors { get; set; } = [];

        public decimal? MinPrice { get; set; }

        public decimal? MaxPrice { get; set; }

        public string? Condition { get; set; }

        public int? CategoryId { get; set; }

        public string? Campus { get; set; }
    }
}
