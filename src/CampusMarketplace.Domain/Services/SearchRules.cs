namespace CampusMarketplace.Domain.Services
{
    public static class SearchRules
    {
        public const string DefaultSort = "newest";

        public static readonly string[] SortOptions = [DefaultSort, "price_asc", "price_desc"];

        public static string NormalizeSort(string? sort)
        {
            return string.IsNullOrWhiteSpace(sort) ? DefaultSort : sort.Trim().ToLowerInvariant();
        }

        public static void Validate(string sort, int page, int pageSize)
        {
            if (!SortOptions.Contains(sort))
            {
                throw new InvalidOperationException($"Sort '{sort}' is not valid. Allowed: {string.Join(", ", SortOptions)}.");
            }

            if (page < 1)
            {
                throw new InvalidOperationException("Page must be 1 or greater.");
            }

            if (pageSize < 1 || pageSize > 50)
            {
                throw new InvalidOperationException("PageSize must be between 1 and 50.");
            }
        }
    }
}
