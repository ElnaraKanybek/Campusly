using CampusMarketplace.Catalog.Domain.Enums;
using System.ComponentModel.DataAnnotations;

namespace CampusMarketplace.Catalog.Domain.Entities
{
    public class FilterOption
    {
        public int Id { get; set; }

        public FilterOptionType Type { get; set; }

        [Required]
        [MaxLength(50)]
        public string Value { get; set; } = string.Empty;

        [Required]
        [MaxLength(50)]
        public string DisplayName { get; set; } = string.Empty;

        public int SortOrder { get; set; }

        public bool IsActive { get; set; } = true;
    }
}
