namespace CampusMarketplace.Listings.Domain.Services
{
    public static class SearchRules
    {
        public const string DefaultSort = "newest";
        public const int MaxPageSize = 50;
        public const int MaxTerms = 10;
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

        // Every term adds a branch to the SQL query and EF walks it recursively, so hundreds of terms overflow
        // the stack and take the process down. The cap lives here so no caller can bypass it.
        public static List<string> SplitTerms(string? query)
        {
            var terms = (query ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).ToList();
            if (terms.Count > MaxTerms)
            {
                throw new InvalidOperationException($"A search can have at most {MaxTerms} keywords.");
            }

            return terms;
        }

        // long, because page * pageSize overflows int for large pages and a negative OFFSET is a SQL error.
        public static long Offset(int page, int pageSize)
        {
            return (long)(page - 1) * pageSize;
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
