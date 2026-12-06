using System.ComponentModel.DataAnnotations;

namespace CampusMarketplace.Catalog.Domain.Entities
{
    public class PriceRangePreset
    {
        public int Id { get; set; }

        [Required]
        [MaxLength(50)]
        public string Label { get; set; } = string.Empty;

        public decimal? MinPrice { get; set; }

        public decimal? MaxPrice { get; set; }

        public int SortOrder { get; set; }
    }
}
