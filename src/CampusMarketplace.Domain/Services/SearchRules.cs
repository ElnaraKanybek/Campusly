namespace CampusMarketplace.Domain.Services
{
    public static class SearchRules
    {
        public const string DefaultSort = "newest";
        public const int MaxPageSize = 50;
        public const int SnippetLength = 150;

        public static readonly string[] SortOptions = [DefaultSort, "price_asc", "price_desc"];

        public static string NormalizeSort(string? sort)
        {
            var normalized = string.IsNullOrWhiteSpace(sort) ? DefaultSort : sort.Trim().ToLowerInvariant();
            if (!SortOptions.Contains(normalized))
            {
                throw new InvalidOperationException($"Sort '{sort!.Trim()}' is not valid. Allowed: {string.Join(", ", SortOptions)}.");
            }

            return normalized;
        }

        public static void Validate(int page, int pageSize)
        {
            if (page < 1)
            {
                throw new InvalidOperationException("Page must be 1 or greater.");
            }

            if (pageSize < 1 || pageSize > MaxPageSize)
            {
                throw new InvalidOperationException($"PageSize must be between 1 and {MaxPageSize}.");
            }
        }

        public static List<string> SplitTerms(string? query)
        {
            return (query ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).ToList();
        }

        public static int TotalPages(int totalCount, int pageSize)
        {
            if (pageSize < 1)
            {
                throw new InvalidOperationException("PageSize must be 1 or greater.");
            }

            return (int)Math.Ceiling(totalCount / (double)pageSize);
        }

        public static string Snippet(string description)
        {
            return description.Length > SnippetLength ? description[..SnippetLength] : description;
        }
    }
}
